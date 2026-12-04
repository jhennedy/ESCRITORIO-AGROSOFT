using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;

namespace Agrosoft.Core.Tests.Common;

public class ModelosTests
{
    private static Usuario CrearUsuario(string nombre = "Carlos", string apellido = "Mendoza") =>
        new("1", nombre, apellido, "admin@agrosoft.co", "1023456789", "3101234567", Rol.Administrador, EstadoUsuario.Activo);

    [Fact]
    public void Usuario_CalculaNombreCompletoEIniciales()
    {
        var usuario = CrearUsuario("carlos", "mendoza");

        Assert.Equal("carlos mendoza", usuario.NombreCompleto);
        Assert.Equal("CM", usuario.Iniciales);
    }

    [Fact]
    public void Usuario_SinApellido_UsaSoloLaInicialDelNombre()
    {
        var usuario = CrearUsuario("Laura", "");

        Assert.Equal("Laura", usuario.NombreCompleto);
        Assert.Equal("L", usuario.Iniciales);
    }

    [Fact]
    public void CredencialesLogin_ToString_NoExponeLaContrasena() =>
        Assert.DoesNotContain("secreta", new CredencialesLogin("a@b.co", "secreta").ToString(), StringComparison.Ordinal);

    [Fact]
    public void SesionUsuario_ToString_NoExponeElToken()
    {
        var sesion = new SesionUsuario(CrearUsuario(), "token-super-secreto", null, EsSimulada: false);

        Assert.DoesNotContain("token-super-secreto", sesion.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Rol.Administrador, "Administrador")]
    [InlineData(Rol.Tecnico, "Encargado técnico")]
    [InlineData(Rol.Aprendiz, "Aprendiz")]
    public void Rol_TieneNombreVisible(Rol rol, string esperado) =>
        Assert.Equal(esperado, rol.ANombreVisible());

    [Fact]
    public void Result_Exito_TieneValorYNoError()
    {
        var resultado = Result<int>.Exito(5);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(5, resultado.Valor);
        Assert.Null(resultado.Error);
    }

    [Fact]
    public void Result_Fallo_TieneError()
    {
        var resultado = Result<int>.Fallo(ErroresAutenticacion.CredencialesInvalidas);

        Assert.False(resultado.EsExitoso);
        Assert.Same(ErroresAutenticacion.CredencialesInvalidas, resultado.Error);
    }

    [Fact]
    public void Result_FalloSinError_LanzaExcepcion() =>
        Assert.Throws<ArgumentNullException>(() => Result<int>.Fallo(null!));
}
