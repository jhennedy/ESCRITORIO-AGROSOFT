using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Modules.Auth.ViewModels;
using Agrosoft.Infrastructure.Auth;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Desktop.Tests.Modules.Auth;

/// <summary>Registro, verificación de correo y recuperación de contraseña (Login.tsx).</summary>
public class AccesoViewModelTests
{
    /// <summary>Reloj manual: solo se adelanta cuando la prueba lo pide.</summary>
    private sealed class RelojManual : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private static (LoginViewModel Vm, DemoRegistroCuentasService Registro, RelojManual Reloj) Crear()
    {
        var registro = new DemoRegistroCuentasService();
        var reloj = new RelojManual();
        var vm = new LoginViewModel(
            new AuthServiceFalso(Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas)), new PreferenciasFalsas(),
            NullLogger<LoginViewModel>.Instance, registro, reloj);
        return (vm, registro, reloj);
    }

    private static void Llenar(LoginViewModel vm, string correo = "nuevo@agrosoft.co")
    {
        vm.RegNombre = "Sofía";
        vm.RegApellido = "Vargas";
        vm.RegCorreo = correo;
        vm.RegTelefono = "310 555 0182";
        vm.RegContrasena = "Agrosoft2026";
        vm.RegConfirmacion = "Agrosoft2026";
    }

    [Fact]
    public void Validaciones_DeRegistroConMensajesDelPrototipo()
    {
        Assert.Equal("El nombre es obligatorio.", RegistroValidator.ValidarRegistro("", "V", "a@b.co", "", "", "Clave1234", "Clave1234"));
        Assert.Equal("El correo no tiene un formato válido.", RegistroValidator.ValidarRegistro("S", "V", "correo", "", "", "Clave1234", "Clave1234"));
        Assert.Equal("El teléfono solo debe contener dígitos (7–15 caracteres).", RegistroValidator.ValidarRegistro("S", "V", "a@b.co", "31a", "", "Clave1234", "Clave1234"));
        Assert.Equal("La identificación solo debe contener dígitos (5–15 caracteres).", RegistroValidator.ValidarRegistro("S", "V", "a@b.co", "", "12", "Clave1234", "Clave1234"));
        Assert.Equal("La contraseña debe tener al menos 8 caracteres.", RegistroValidator.ValidarContrasena("Ab1", "Ab1"));
        Assert.Equal("La contraseña debe incluir al menos una letra mayúscula.", RegistroValidator.ValidarContrasena("clave1234", "clave1234"));
        Assert.Equal("La contraseña debe incluir al menos un número.", RegistroValidator.ValidarContrasena("ClaveSegura", "ClaveSegura"));
        Assert.Equal("Las contraseñas no coinciden.", RegistroValidator.ValidarContrasena("Clave1234", "Clave12345"));
        Assert.Null(RegistroValidator.ValidarRegistro("S", "V", "a@b.co", "310 555 0182", "1075000111", "Clave1234", "Clave1234"));
    }

    [Fact]
    public async Task Registro_VerificaConCodigoYVuelveAlLogin()
    {
        var (vm, registro, _) = Crear();
        vm.IrARegistroCommand.Execute(null);
        Assert.True(vm.EsRegistro);

        await vm.CrearCuentaCommand.ExecuteAsync(null);
        Assert.Equal("El nombre es obligatorio.", vm.RegError);

        Llenar(vm);
        await vm.CrearCuentaCommand.ExecuteAsync(null);
        Assert.True(vm.EsVerificar);
        Assert.Equal("•••••••@agrosoft.co", vm.CorreoEnmascarado);
        Assert.Equal("El código vence en 10 min", vm.TextoVencimiento);
        Assert.False(vm.VerificarCommand.CanExecute(null));

        Assert.Equal(3, vm.EscribirCodigo(0, "12a"));
        Assert.Equal(["1", "2", "A", "", "", ""], vm.Codigo.Select(c => c.Valor));
        vm.EscribirCodigo(0, "123457");
        Assert.True(vm.VerificarCommand.CanExecute(null));
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.Equal("Código incorrecto. Te quedan 4 intento(s).", vm.ErrorVerificacion);

        vm.EscribirCodigo(0, "123456");
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.True(vm.EsLogin);
        Assert.True(vm.CorreoVerificado);
        Assert.Equal("Correo verificado. Ya puedes iniciar sesión con tu cuenta.", vm.TextoCorreoVerificado);
        Assert.Equal("nuevo@agrosoft.co", vm.Correo);
        var solicitud = Assert.Single(registro.Solicitudes);
        Assert.Equal(("Sofía", "aprendiz"), (solicitud.Nombre, solicitud.Rol));
    }

    [Fact]
    public async Task Verificacion_CorreoExistenteCodigoVencidoYReenvio()
    {
        var (vm, _, reloj) = Crear();
        Llenar(vm, "admin@agrosoft.co");
        await vm.CrearCuentaCommand.ExecuteAsync(null);
        vm.EscribirCodigo(0, LoginViewModel.CodigoSimulado);
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.Equal("Este correo ya está registrado. Intenta iniciar sesión.", vm.ErrorVerificacion);

        reloj.Ahora = reloj.Ahora.AddSeconds(125);
        vm.ActualizarCuentaRegresiva();
        Assert.Equal("7:55 min", vm.TextoVencimiento);

        vm.ReenviarCodigoCommand.Execute(null);
        Assert.Equal("Te enviamos un código nuevo. Revisa también la carpeta de spam.", vm.AvisoReenvio);
        Assert.Equal(string.Empty, vm.Codigo[0].Valor);
        vm.ReenviarCodigoCommand.Execute(null);
        Assert.Equal("Espera 60 segundos antes de pedir otro código.", vm.ErrorReenvio);

        reloj.Ahora = reloj.Ahora.AddMinutes(11);
        vm.ActualizarCuentaRegresiva();
        Assert.Equal("El código venció", vm.TextoVencimiento);
        vm.EscribirCodigo(0, LoginViewModel.CodigoSimulado);
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.Equal("El código no es válido o ya venció. Solicita uno nuevo.", vm.ErrorVerificacion);
    }

    /// <summary>Registro que imita a la API: valida el código en el «servidor» y puede rechazar cada paso.</summary>
    private sealed class RegistroApiFalso : IRegistroCuentasService
    {
        public bool EsSimulado => false;

        public string? ErrorSolicitud { get; init; }

        public string? ErrorReenvio { get; set; }

        public string CodigoValido { get; init; } = "AB3K9Z";

        public List<string> Llamadas { get; } = [];

        public SolicitudRegistro? Solicitud { get; private set; }

        public Task<bool> RegistrarAsync(SolicitudRegistro solicitud, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Con la API no se usa.");

        public Task SolicitarCodigoAsync(SolicitudRegistro solicitud, string contrasena, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"registro:{solicitud.Correo}|{contrasena}");
            Solicitud = solicitud;
            return ErrorSolicitud is null ? Task.CompletedTask : throw new ServicioDatosException(ErrorSolicitud);
        }

        public Task VerificarCodigoAsync(string correo, string codigo, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"verificar:{correo}|{codigo}");
            return codigo == CodigoValido
                ? Task.CompletedTask
                : throw new ServicioDatosException("Código incorrecto. Te quedan 4 intento(s).");
        }

        public Task ReenviarCodigoAsync(string correo, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"reenviar:{correo}");
            return ErrorReenvio is null ? Task.CompletedTask : throw new ServicioDatosException(ErrorReenvio);
        }
    }

    private static LoginViewModel CrearConApi(RegistroApiFalso registro) => new(
        new AuthServiceFalso(Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas)), new PreferenciasFalsas(),
        NullLogger<LoginViewModel>.Instance, registro, new RelojManual(), codificarFoto: ruta => $"data:image/jpeg;base64,{ruta.Length}");

    [Fact]
    public async Task RegistroConApi_ElServidorEnviaYValidaElCodigo()
    {
        var registro = new RegistroApiFalso();
        var vm = CrearConApi(registro);
        Assert.False(vm.RegistroSimulado);
        Llenar(vm);
        vm.RegIdentificacion = "1075000111";
        vm.RegPrograma = "Agricultores";
        vm.RegFicha = "3225999";
        vm.RegFoto = "C:/fotos/yo.png";

        await vm.CrearCuentaCommand.ExecuteAsync(null);
        Assert.True(vm.EsVerificar);
        Assert.Equal(["registro:nuevo@agrosoft.co|Agrosoft2026"], registro.Llamadas);
        Assert.Equal(("Agricultores", "3225999", "data:image/jpeg;base64,15"),
            (registro.Solicitud!.ProgramaFormacion, registro.Solicitud.IdFicha, registro.Solicitud.Foto));

        // El código de la simulación no sirve: lo decide el servidor.
        vm.EscribirCodigo(0, LoginViewModel.CodigoSimulado);
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.Equal("Código incorrecto. Te quedan 4 intento(s).", vm.ErrorVerificacion);
        Assert.True(vm.EsVerificar);

        vm.EscribirCodigo(0, "ab3k9z");
        await vm.VerificarCommand.ExecuteAsync(null);
        Assert.True(vm.EsLogin);
        Assert.True(vm.CorreoVerificado);
        Assert.Equal("nuevo@agrosoft.co", vm.Correo);
        Assert.Equal("verificar:nuevo@agrosoft.co|AB3K9Z", registro.Llamadas[^1]);
        // El Aprendiz ya no necesita aprobación; el Encargado técnico sí.
        Assert.Equal("Correo verificado. Ya puedes iniciar sesión con tu cuenta.", vm.TextoCorreoVerificado);
        vm.RegRol = "productor";
        Assert.Equal("Correo verificado. Un administrador revisará tu solicitud antes de activar el acceso.", vm.TextoCorreoVerificado);
    }

    [Theory]
    [InlineData("Ya existe un usuario con ese correo", "Este correo ya está registrado. Intenta iniciar sesión.")]
    [InlineData("La identificación es obligatoria.", "La identificación es obligatoria.")]
    public async Task RegistroConApi_RechazoDelServidor_SeMuestraEnElFormulario(string servidor, string mostrado)
    {
        var vm = CrearConApi(new RegistroApiFalso { ErrorSolicitud = servidor });
        Llenar(vm);

        await vm.CrearCuentaCommand.ExecuteAsync(null);

        Assert.Equal(mostrado, vm.RegError);
        Assert.False(vm.EsVerificar);
        Assert.False(vm.EstaCargando);
    }

    [Fact]
    public async Task RegistroConApi_ReenvioUsaElServidorYMuestraSuEspera()
    {
        var registro = new RegistroApiFalso();
        var vm = CrearConApi(registro);
        Llenar(vm);
        vm.RegIdentificacion = "1075000111";
        await vm.CrearCuentaCommand.ExecuteAsync(null);

        await vm.ReenviarCodigoCommand.ExecuteAsync(null);
        Assert.Equal("Te enviamos un código nuevo. Revisa también la carpeta de spam.", vm.AvisoReenvio);
        Assert.Equal("reenviar:nuevo@agrosoft.co", registro.Llamadas[^1]);

        registro.ErrorReenvio = "Espera 60 segundos antes de pedir otro código.";
        await vm.ReenviarCodigoCommand.ExecuteAsync(null);
        Assert.Null(vm.AvisoReenvio);
        Assert.Equal("Espera 60 segundos antes de pedir otro código.", vm.ErrorReenvio);
    }

    private sealed class RecuperacionApiFalsa(string? error = null, string? errorCodigo = null) : IRecuperacionContrasenaService
    {
        public bool EsSimulado => false;

        public List<string> Correos { get; } = [];

        public List<(string Correo, string Codigo, string Nueva)> Restablecimientos { get; } = [];

        public Task SolicitarEnlaceAsync(string correo, CancellationToken cancellationToken = default)
        {
            Correos.Add(correo);
            return error is null ? Task.CompletedTask : throw new ServicioDatosException(error);
        }

        public Task RestablecerConCodigoAsync(string correo, string codigo, string contrasenaNueva, CancellationToken cancellationToken = default)
        {
            Restablecimientos.Add((correo, codigo, contrasenaNueva));
            return errorCodigo is null ? Task.CompletedTask : throw new ServicioDatosException(errorCodigo);
        }
    }

    private static async Task<LoginViewModel> EnNuevaContrasenaConApi(RecuperacionApiFalsa recuperacion)
    {
        var vm = CrearConRecuperacion(recuperacion);
        vm.IrARecuperarCommand.Execute(null);
        vm.CorreoRecuperacion = "sofia@agrosoft.co";
        await vm.EnviarEnlaceCommand.ExecuteAsync(null);
        vm.IngresarCodigoCommand.Execute(null);
        return vm;
    }

    [Fact]
    public async Task RecuperacionConApi_ConElCodigoDelCorreo_RestableceEnElEscritorio()
    {
        var recuperacion = new RecuperacionApiFalsa();
        var vm = await EnNuevaContrasenaConApi(recuperacion);
        Assert.True(vm.EsNueva);
        Assert.Null(vm.ErrorNuevaContrasena);

        vm.NuevaContrasena = "NuevaClave1";
        vm.ConfirmacionContrasena = "NuevaClave1";
        await vm.RestablecerCommand.ExecuteAsync(null);
        Assert.Equal(LoginViewModel.MensajeCodigoIncompleto, vm.ErrorNuevaContrasena);
        Assert.Empty(recuperacion.Restablecimientos);

        vm.EscribirCodigo(0, "ab3k9z");
        Assert.Null(vm.ErrorNuevaContrasena);
        await vm.RestablecerCommand.ExecuteAsync(null);

        Assert.True(vm.EsActualizada);
        Assert.Equal([("sofia@agrosoft.co", "AB3K9Z", "NuevaClave1")], recuperacion.Restablecimientos);
        Assert.Equal(string.Empty, vm.NuevaContrasena);
    }

    [Fact]
    public async Task RecuperacionConApi_CodigoIncorrecto_MuestraElMensajeDelServidor()
    {
        var vm = await EnNuevaContrasenaConApi(new RecuperacionApiFalsa(errorCodigo: "Código incorrecto. Te quedan 4 intento(s)."));
        vm.EscribirCodigo(0, "ZZZZZZ");
        vm.NuevaContrasena = "NuevaClave1";
        vm.ConfirmacionContrasena = "NuevaClave1";

        await vm.RestablecerCommand.ExecuteAsync(null);

        Assert.True(vm.EsNueva);
        Assert.Equal("Código incorrecto. Te quedan 4 intento(s).", vm.ErrorNuevaContrasena);
        Assert.False(vm.EstaCargando);
    }

    [Fact]
    public async Task RecuperacionConApi_ContrasenaDebil_NoLlamaAlServidor()
    {
        var recuperacion = new RecuperacionApiFalsa();
        var vm = await EnNuevaContrasenaConApi(recuperacion);
        vm.EscribirCodigo(0, "AB3K9Z");
        vm.NuevaContrasena = "corta";
        vm.ConfirmacionContrasena = "corta";

        await vm.RestablecerCommand.ExecuteAsync(null);

        Assert.NotNull(vm.ErrorNuevaContrasena);
        Assert.Empty(recuperacion.Restablecimientos);
    }

    private static LoginViewModel CrearConRecuperacion(IRecuperacionContrasenaService recuperacion) => new(
        new AuthServiceFalso(Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas)), new PreferenciasFalsas(),
        NullLogger<LoginViewModel>.Instance, new DemoRegistroCuentasService(), new RelojManual(), recuperacion: recuperacion);

    [Fact]
    public async Task RecuperacionConApi_EnviaElCorreoRealYOcultaElEnlaceDePrueba()
    {
        var recuperacion = new RecuperacionApiFalsa();
        var vm = CrearConRecuperacion(recuperacion);
        Assert.False(vm.RecuperacionSimulada);
        vm.IrARecuperarCommand.Execute(null);

        await vm.EnviarEnlaceCommand.ExecuteAsync(null);
        Assert.Equal(LoginValidator.MensajeCorreoRequerido, vm.ErrorRecuperacion);
        Assert.Empty(recuperacion.Correos);

        vm.CorreoRecuperacion = "sofia@agrosoft.co";
        await vm.EnviarEnlaceCommand.ExecuteAsync(null);

        Assert.True(vm.EsEnviada);
        Assert.Equal(["sofia@agrosoft.co"], recuperacion.Correos);
        Assert.False(vm.EstaCargando);
    }

    [Fact]
    public async Task RecuperacionConApi_SinConexion_MuestraElErrorYNoAvanza()
    {
        var vm = CrearConRecuperacion(new RecuperacionApiFalsa(ErroresDatos.SinConexion.Mensaje));
        vm.IrARecuperarCommand.Execute(null);
        vm.CorreoRecuperacion = "sofia@agrosoft.co";

        await vm.EnviarEnlaceCommand.ExecuteAsync(null);

        Assert.True(vm.EsRecuperar);
        Assert.Equal(ErroresDatos.SinConexion.Mensaje, vm.ErrorRecuperacion);
    }

    [Fact]
    public void RecuperacionSimulada_PorDefecto() => Assert.True(Crear().Vm.RecuperacionSimulada);

    [Fact]
    public async Task Recuperacion_EnlaceDePruebaYNuevaContrasena()
    {
        var (vm, _, reloj) = Crear();
        vm.IrARecuperarCommand.Execute(null);
        vm.EnviarEnlaceCommand.Execute(null);
        Assert.Equal(LoginValidator.MensajeCorreoRequerido, vm.ErrorRecuperacion);

        vm.CorreoRecuperacion = "admin@agrosoft.co";
        vm.EnviarEnlaceCommand.Execute(null);
        Assert.True(vm.EsEnviada);

        vm.AbrirEnlaceCommand.Execute(null);
        Assert.True(vm.EsNueva);
        Assert.Null(vm.ErrorNuevaContrasena);

        vm.NuevaContrasena = "nueva";
        await vm.RestablecerCommand.ExecuteAsync(null);
        Assert.Equal("La contraseña debe tener al menos 8 caracteres.", vm.ErrorNuevaContrasena);

        vm.NuevaContrasena = "NuevaClave1";
        vm.ConfirmacionContrasena = "NuevaClave1";
        await vm.RestablecerCommand.ExecuteAsync(null);
        Assert.True(vm.EsActualizada);

        // El enlace es de un solo uso y vence a los 10 minutos.
        vm.AbrirEnlaceCommand.Execute(null);
        Assert.Equal("El enlace no es válido o ya venció. Solicita uno nuevo.", vm.ErrorNuevaContrasena);
        vm.CorreoRecuperacion = "admin@agrosoft.co";
        vm.EnviarEnlaceCommand.Execute(null);
        reloj.Ahora = reloj.Ahora.AddMinutes(11);
        vm.AbrirEnlaceCommand.Execute(null);
        Assert.NotNull(vm.ErrorNuevaContrasena);

        vm.VolverALoginCommand.Execute(null);
        Assert.True(vm.EsLogin);
    }
}
