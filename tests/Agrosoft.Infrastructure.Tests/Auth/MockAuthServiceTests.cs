using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Auth;
using Agrosoft.Infrastructure.Configuration;
using Agrosoft.Infrastructure.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Agrosoft.Infrastructure.Tests.Auth;

public class MockAuthServiceTests
{
    private const string Contrasena = "clave-de-prueba";
    private readonly SessionService _sesion = new();

    private MockAuthService CrearServicio(string contrasena = Contrasena) =>
        new(_sesion,
            Options.Create(new AuthOptions { Mock = new MockAuthOptions { ContrasenaDesarrollo = contrasena, RetardoSimuladoMs = 0 } }),
            NullLogger<MockAuthService>.Instance);

    [Theory]
    [InlineData("admin@agrosoft.co", Rol.Administrador)]
    [InlineData("TECNICO@agrosoft.co", Rol.Tecnico)]
    [InlineData(" aprendiz@agrosoft.co ", Rol.Aprendiz)]
    public async Task UsuarioActivo_ConContrasenaCorrecta_IniciaSesionSimulada(string correo, Rol rol)
    {
        var resultado = await CrearServicio().IniciarSesionAsync(new CredencialesLogin(correo, Contrasena));

        Assert.True(resultado.EsExitoso);
        Assert.Equal(rol, resultado.Valor!.Usuario.Rol);
        Assert.True(resultado.Valor.EsSimulada);
        Assert.Null(resultado.Valor.TokenAcceso);
        Assert.True(_sesion.EstaAutenticado);
    }

    [Theory]
    [InlineData("admin@agrosoft.co", "incorrecta")]
    [InlineData("noexiste@agrosoft.co", Contrasena)]
    [InlineData("sandra.l@agrosoft.co", Contrasena)]
    public async Task CredencialesInvalidasOCuentaInactiva_DevuelvenElMismoError(string correo, string contrasena)
    {
        var resultado = await CrearServicio().IniciarSesionAsync(new CredencialesLogin(correo, contrasena));

        Assert.Same(ErroresAutenticacion.CredencialesInvalidas, resultado.Error);
        Assert.False(_sesion.EstaAutenticado);
    }

    [Fact]
    public async Task SinContrasenaConfigurada_DevuelveConfiguracionInvalida()
    {
        var resultado = await CrearServicio(contrasena: "").IniciarSesionAsync(new CredencialesLogin("admin@agrosoft.co", ""));

        Assert.Same(ErroresAutenticacion.ConfiguracionInvalida, resultado.Error);
    }

    [Fact]
    public async Task CerrarSesion_FinalizaLaSesion()
    {
        var servicio = CrearServicio();
        await servicio.IniciarSesionAsync(new CredencialesLogin("admin@agrosoft.co", Contrasena));

        await servicio.CerrarSesionAsync();

        Assert.False(_sesion.EstaAutenticado);
    }
}
