using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Auth.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Desktop.Tests.Modules.Auth;

public class LoginViewModelTests
{
    private static readonly SesionUsuario SesionValida = new(
        new Usuario("1", "Carlos", "Mendoza", "admin@agrosoft.co", "", "", Rol.Administrador, EstadoUsuario.Activo),
        null, null, true);

    private static LoginViewModel Crear(AuthServiceFalso auth, PreferenciasFalsas preferencias) =>
        new(auth, preferencias, NullLogger<LoginViewModel>.Instance);

    [Fact]
    public void AlIniciar_CargaElCorreoRecordado()
    {
        var vm = Crear(new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida)), new PreferenciasFalsas("admin@agrosoft.co"));

        Assert.Equal("admin@agrosoft.co", vm.Correo);
        Assert.True(vm.Recordarme);
        Assert.Equal(string.Empty, vm.Contrasena);
    }

    [Fact]
    public async Task DatosInvalidos_MuestraErrorSinLlamarAlServicio()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida));
        var vm = Crear(auth, new PreferenciasFalsas());
        vm.Correo = "no-es-correo";
        vm.Contrasena = "clave";

        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Equal(LoginValidator.MensajeCorreoInvalido, vm.MensajeError);
        Assert.Null(auth.UltimasCredenciales);
    }

    [Fact]
    public async Task LoginExitoso_NormalizaCorreoRecuerdaloYLimpiaContrasena()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida));
        var preferencias = new PreferenciasFalsas();
        var vm = Crear(auth, preferencias);
        vm.Correo = "  Admin@Agrosoft.CO ";
        vm.Contrasena = "clave";
        vm.Recordarme = true;

        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Equal("admin@agrosoft.co", auth.UltimasCredenciales?.Correo);
        Assert.Equal("admin@agrosoft.co", preferencias.Correo);
        Assert.Equal(string.Empty, vm.Contrasena);
        Assert.Null(vm.MensajeError);
        Assert.False(vm.EstaCargando);
    }

    [Fact]
    public async Task LoginExitoso_SinRecordarme_OlvidaElCorreo()
    {
        var preferencias = new PreferenciasFalsas("anterior@agrosoft.co");
        var vm = Crear(new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida)), preferencias);
        vm.Contrasena = "clave";
        vm.Recordarme = false;

        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Null(preferencias.Correo);
    }

    [Fact]
    public async Task LoginFallido_MuestraElMensajeDelError()
    {
        var vm = Crear(
            new AuthServiceFalso(Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas)),
            new PreferenciasFalsas());
        vm.Correo = "admin@agrosoft.co";
        vm.Contrasena = "mala";

        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Equal(ErroresAutenticacion.CredencialesInvalidas.Mensaje, vm.MensajeError);
        Assert.Equal("mala", vm.Contrasena);
    }

    [Fact]
    public void EditarCampos_LimpiaElError()
    {
        var vm = Crear(new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida)), new PreferenciasFalsas());
        vm.MensajeError = "error";

        vm.Correo = "otro@agrosoft.co";

        Assert.Null(vm.MensajeError);
    }

    [Fact]
    public void FuncionPendiente_MuestraMensajeInformativo()
    {
        var vm = Crear(new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida)), new PreferenciasFalsas());

        vm.MostrarFuncionPendienteCommand.Execute("El registro");

        Assert.Equal("El registro estará disponible en una próxima fase.", vm.MensajeInformativo);
    }
}
