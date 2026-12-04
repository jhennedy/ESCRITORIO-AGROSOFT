using System.IO;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.General.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Notifications;
using CommunityToolkit.Mvvm.Messaging;

namespace Agrosoft.Desktop.Tests.Modules.General;

/// <summary>Notificaciones, Mi Perfil y Configuración.</summary>
public class GeneralViewModelTests
{
    private sealed class SelectorFalso : ISelectorArchivos
    {
        public string? SeleccionarImagen() => null;

        public string? GuardarComo(string nombreSugerido, string filtro) => null;
    }

    [Fact]
    public async Task Notificaciones_FiltranYSeMarcanComoLeidas()
    {
        var pagina = new NotificacionesViewModel(new DemoNotificacionesService(), Sesiones.Con(Rol.Aprendiz), new WeakReferenceMessenger());
        await pagina.CargarAsync();

        Assert.Equal((3, 7, "3 sin leer"), (pagina.NoLeidas, pagina.Total, pagina.TextoNoLeidas));
        Assert.Equal(("CRITICA", "Sensor", "Radio"), (pagina.Tarjetas[0].Urgencia.Texto, pagina.Tarjetas[0].Tipo.Texto, pagina.Tarjetas[0].Icono));

        pagina.FiltroTipo = "Inventario";
        Assert.Equal(["4", "7"], pagina.Tarjetas.Select(t => t.Id));
        pagina.FiltroTipo = NotificacionesViewModel.Todos;
        pagina.FiltroLectura = "no_leidas";
        Assert.Equal(3, pagina.Tarjetas.Count);

        await pagina.MarcarLeidaCommand.ExecuteAsync(pagina.Tarjetas[0]);
        Assert.Equal(2, pagina.NoLeidas);
        await pagina.MarcarTodasCommand.ExecuteAsync(null);
        Assert.False(pagina.HayNoLeidas);
        Assert.True(pagina.SinNotificaciones);
    }

    [Fact]
    public async Task Perfil_ValidaGuardaYActualizaLaSesion()
    {
        PerfilViewModel.RetardoGuardado = TimeSpan.Zero;
        var sesion = Sesiones.Con(Rol.Administrador);
        var pagina = new PerfilViewModel(sesion, new Notificador(), new DialogService(), new SelectorFalso());

        Assert.Equal(("Carlos Mendoza", "CM", "Administrador"), (pagina.NombreGuardado, pagina.Iniciales, pagina.RolVisible));
        Assert.False(pagina.Errores.HayErrores);

        pagina.EditarCommand.Execute(null);
        pagina.Correo = "correo-invalido";
        Assert.Equal("Ingresa un correo válido.", pagina.Errores.Correo);
        Assert.False(pagina.PuedeGuardar);

        pagina.Correo = "carlos@agrosoft.co";
        pagina.Telefono = "3001112233";
        Assert.True(pagina.TieneCambiosSinGuardar);
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.False(pagina.Editando);
        Assert.Equal("carlos@agrosoft.co", sesion.SesionActual!.Usuario.Correo);
        Assert.Equal("carlos@agrosoft.co", pagina.CorreoGuardado);
    }

    [Fact]
    public void Perfil_ConCambios_PideConfirmarAntesDeSalir()
    {
        var dialogos = new DialogService();
        var pagina = new PerfilViewModel(Sesiones.Con(Rol.Tecnico), new Notificador(), dialogos, new SelectorFalso());
        pagina.EditarCommand.Execute(null);
        pagina.Nombre = "Laura";
        var salio = false;

        pagina.ConfirmarSalida(() => salio = true);
        var aviso = Assert.IsType<SalirSinGuardarViewModel>(dialogos.Actual);
        aviso.SalirSinGuardarCommand.Execute(null);

        Assert.True(salio);
        Assert.Equal("Carlos", pagina.Nombre);
        Assert.False(pagina.TieneCambiosSinGuardar);
    }

    [Fact]
    public async Task Perfil_CambioDeContrasena_ExigeCoincidencia()
    {
        PerfilViewModel.RetardoGuardado = TimeSpan.Zero;
        var pagina = new PerfilViewModel(Sesiones.Con(Rol.Aprendiz), new Notificador(), new DialogService(), new SelectorFalso());

        pagina.AlternarSeguridadCommand.Execute(null);
        Assert.Equal("Cerrar", pagina.TextoBotonSeguridad);
        pagina.ContrasenaActual = "actual";
        pagina.ContrasenaNueva = "Nueva2026";
        pagina.ContrasenaConfirmacion = "Otra";
        Assert.Equal("Las contraseñas no coinciden.", pagina.ErrorConfirmacion);
        Assert.False(pagina.PuedeActualizarContrasena);

        pagina.ContrasenaConfirmacion = "Nueva2026";
        await pagina.ActualizarContrasenaCommand.ExecuteAsync(null);
        Assert.False(pagina.SeguridadAbierta);
        Assert.Equal(string.Empty, pagina.ContrasenaNueva);
    }

    /// <summary>Servicio de perfil que imita las respuestas de la API (y sus rechazos).</summary>
    private sealed class PerfilFalso(Agrosoft.Core.Auth.ISessionService sesion) : IPerfilService
    {
        public string? ErrorCorreo { get; init; }

        public string? ErrorContrasena { get; init; }

        public string? ErrorFoto { get; init; }

        public List<string> Llamadas { get; } = [];

        public Task<Usuario> ActualizarDatosAsync(string nombre, string apellido, string telefono, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"datos:{nombre}|{apellido}|{telefono}");
            var usuario = sesion.SesionActual!.Usuario with { Nombre = nombre, Apellido = apellido, Telefono = telefono };
            sesion.ActualizarUsuario(usuario);
            return Task.FromResult(usuario);
        }

        public Task<Usuario> CambiarCorreoAsync(string correo, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"correo:{correo}");
            if (ErrorCorreo is not null)
            {
                throw new ServicioDatosException(ErrorCorreo);
            }

            var usuario = sesion.SesionActual!.Usuario with { Correo = correo };
            sesion.ActualizarUsuario(usuario);
            return Task.FromResult(usuario);
        }

        public Task CambiarContrasenaAsync(string contrasenaActual, string contrasenaNueva, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"contrasena:{contrasenaActual}>{contrasenaNueva}");
            return ErrorContrasena is null ? Task.CompletedTask : throw new ServicioDatosException(ErrorContrasena);
        }

        public Task GuardarFotoAsync(string? fotoDataUrl, CancellationToken cancellationToken = default)
        {
            Llamadas.Add($"foto:{fotoDataUrl ?? "null"}");
            return ErrorFoto is null ? Task.CompletedTask : throw new ServicioDatosException(ErrorFoto);
        }
    }

    [Fact]
    public async Task Perfil_ConApi_GuardaDatosYCorreoDelAdministrador()
    {
        var sesion = Sesiones.Con(Rol.Administrador);
        var perfil = new PerfilFalso(sesion);
        var notificador = new Notificador();
        var pagina = new PerfilViewModel(sesion, notificador, new DialogService(), new SelectorFalso(), perfil);

        pagina.EditarCommand.Execute(null);
        pagina.Telefono = "3001112233";
        pagina.Correo = "carlos@agrosoft.co";
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(["datos:Carlos|Mendoza|3001112233", "correo:carlos@agrosoft.co"], perfil.Llamadas);
        Assert.False(pagina.Editando);
        Assert.Equal(("carlos@agrosoft.co", "Cambios guardados"), (pagina.CorreoGuardado, notificador.Mensaje));
    }

    [Fact]
    public async Task Perfil_ConApi_CorreoRechazado_GuardaLoDemasYMuestraElErrorBajoCorreo()
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        var perfil = new PerfilFalso(sesion) { ErrorCorreo = "Solo el administrador puede cambiar: correo" };
        var notificador = new Notificador();
        var pagina = new PerfilViewModel(sesion, notificador, new DialogService(), new SelectorFalso(), perfil);

        pagina.EditarCommand.Execute(null);
        pagina.Nombre = "Andrés";
        pagina.Telefono = "3001112233";
        pagina.Correo = "otro@agrosoft.co";
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.True(pagina.Editando);
        Assert.Equal("Solo el administrador puede cambiar el correo.", pagina.Errores.Correo);
        Assert.Equal(("Andrés Mendoza", "admin@agrosoft.co"), (pagina.NombreGuardado, pagina.CorreoGuardado));
        Assert.Equal("Andrés", sesion.SesionActual!.Usuario.Nombre);
        Assert.Null(notificador.Mensaje);

        // Al corregir el correo desaparece el error; al descartar vuelve el correo guardado.
        pagina.Correo = "otro2@agrosoft.co";
        Assert.Null(pagina.Errores.Correo);
        pagina.DescartarCommand.Execute(null);
        Assert.Equal("admin@agrosoft.co", pagina.Correo);
    }

    [Fact]
    public async Task Perfil_ConApi_SinConexion_MuestraElErrorYConservaLoEscrito()
    {
        var sesion = Sesiones.Con(Rol.Tecnico);
        var perfil = new FallaDatos();
        var pagina = new PerfilViewModel(sesion, new Notificador(), new DialogService(), new SelectorFalso(), perfil);

        pagina.EditarCommand.Execute(null);
        pagina.Telefono = "3001112233";
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.True(pagina.Editando);
        Assert.Equal(ErroresDatos.SinConexion.Mensaje, pagina.ErrorGuardado);
        Assert.Equal("3001112233", pagina.Telefono);
    }

    private sealed class FallaDatos : IPerfilService
    {
        public Task<Usuario> ActualizarDatosAsync(string nombre, string apellido, string telefono, CancellationToken cancellationToken = default) =>
            throw new ServicioDatosException(ErroresDatos.SinConexion);

        public Task<Usuario> CambiarCorreoAsync(string correo, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task CambiarContrasenaAsync(string contrasenaActual, string contrasenaNueva, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task GuardarFotoAsync(string? fotoDataUrl, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("La contraseña actual es incorrecta", "actual")]
    [InlineData("La nueva contraseña debe ser diferente a la actual", "nueva")]
    [InlineData("El servidor de Agrosoft tuvo un problema.", "general")]
    public async Task Perfil_ConApi_ErrorDeContrasena_SeMuestraBajoSuCampo(string mensaje, string campo)
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        var notificador = new Notificador();
        var pagina = new PerfilViewModel(sesion, notificador, new DialogService(), new SelectorFalso(), new PerfilFalso(sesion) { ErrorContrasena = mensaje });

        pagina.AlternarSeguridadCommand.Execute(null);
        pagina.ContrasenaActual = "Mala2026";
        pagina.ContrasenaNueva = pagina.ContrasenaConfirmacion = "Nueva2026";
        await pagina.ActualizarContrasenaCommand.ExecuteAsync(null);

        Assert.True(pagina.SeguridadAbierta);
        Assert.Null(notificador.Mensaje);
        Assert.Equal(
            campo switch { "actual" => (mensaje, null, null), "nueva" => (null, mensaje, null), _ => ((string?)null, (string?)null, mensaje) },
            (pagina.ErrorContrasenaActual, pagina.ErrorContrasenaNueva, pagina.ErrorContrasena));

        pagina.CancelarContrasenaCommand.Execute(null);
        Assert.Equal(((string?)null, (string?)null, (string?)null), (pagina.ErrorContrasenaActual, pagina.ErrorContrasenaNueva, pagina.ErrorContrasena));
    }

    [Fact]
    public async Task Perfil_ConApi_ContrasenaCorrecta_SeEnviaYCierraElPanel()
    {
        var sesion = Sesiones.Con(Rol.Tecnico);
        var perfil = new PerfilFalso(sesion);
        var notificador = new Notificador();
        var pagina = new PerfilViewModel(sesion, notificador, new DialogService(), new SelectorFalso(), perfil);

        pagina.AlternarSeguridadCommand.Execute(null);
        pagina.ContrasenaActual = "Actual2026";
        pagina.ContrasenaNueva = pagina.ContrasenaConfirmacion = "Nueva2026";
        await pagina.ActualizarContrasenaCommand.ExecuteAsync(null);

        Assert.Equal(["contrasena:Actual2026>Nueva2026"], perfil.Llamadas);
        Assert.False(pagina.SeguridadAbierta);
        Assert.Equal("Contraseña actualizada", notificador.Mensaje);
    }

    [Fact]
    public async Task Perfil_ConApi_FotoSeCodificaYSeGuardaOMuestraElErrorEnElModal()
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        var dialogos = new DialogService();
        var perfil = new PerfilFalso(sesion) { ErrorFoto = "fotoPerfil es demasiado grande (máx. 1 MB)" };
        var pagina = new PerfilViewModel(sesion, new Notificador(), dialogos, new SelectorFalso(), perfil, _ => "data:image/jpeg;base64,CCCC");
        var archivo = Path.Combine(Path.GetTempPath(), $"perfil-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(archivo, [1, 2, 3]);

        pagina.CambiarFotoCommand.Execute(null);
        var modal = Assert.IsType<CambiarFotoViewModel>(dialogos.Actual);
        modal.Cargar(archivo);
        await modal.GuardarCommand.ExecuteAsync(null);
        File.Delete(archivo);

        Assert.Equal("fotoPerfil es demasiado grande (máx. 1 MB)", modal.Error);
        Assert.Same(modal, dialogos.Actual);
        Assert.False(pagina.TieneFoto);
        Assert.Equal(["foto:data:image/jpeg;base64,CCCC"], perfil.Llamadas);
    }

    [Fact]
    public async Task Perfil_ConApi_QuitarFoto_EnviaNull()
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        sesion.ActualizarUsuario(sesion.SesionActual!.Usuario with { Foto = "data:image/png;base64,AAAA" });
        var perfil = new PerfilFalso(sesion);
        var notificador = new Notificador();
        var pagina = new PerfilViewModel(sesion, notificador, new DialogService(), new SelectorFalso(), perfil);
        Assert.True(pagina.TieneFoto);

        await pagina.QuitarFotoCommand.ExecuteAsync(null);

        Assert.Equal(["foto:null"], perfil.Llamadas);
        Assert.False(pagina.TieneFoto);
        Assert.Equal("Foto eliminada", notificador.Mensaje);
    }

    [Theory]
    [InlineData("foto.gif", "Selecciona una imagen JPG o PNG.")]
    public void Perfil_ValidaElFormatoDeLaFoto(string ruta, string error) =>
        Assert.Equal(error, PerfilViewModel.ValidarFoto(ruta));

    [Theory]
    [InlineData(Rol.Administrador, true)]
    [InlineData(Rol.Tecnico, false)]
    [InlineData(Rol.Aprendiz, false)]
    public void Configuracion_SistemaSoloParaAdministrador(Rol rol, bool sistema)
    {
        var notificador = new Notificador();
        var pagina = new ConfiguracionViewModel(Sesiones.Con(rol), notificador);

        Assert.Equal(sistema, pagina.MostrarSistema);
        Assert.Equal(6, pagina.Notificaciones.Count);
        Assert.False(pagina.Notificaciones[4].Activa);
        pagina.GuardarNotificacionesCommand.Execute(null);
        Assert.Equal("Configuración de notificaciones guardada", notificador.Mensaje);
    }

    [Fact]
    public void Navegacion_ConCambiosSinGuardar_NoSaleSinConfirmar()
    {
        var dialogos = new DialogService();
        var perfil = new PerfilViewModel(Sesiones.Con(Rol.Administrador), new Notificador(), dialogos, new SelectorFalso());
        var fabrica = new FabricaPaginasFija(perfil);
        var navegacion = new Agrosoft.Desktop.Navigation.Services.NavigationService(fabrica);
        navegacion.NavegarA(PageKey.Perfil);
        perfil.EditarCommand.Execute(null);
        perfil.Apellido = "Mendoza Ruiz";

        navegacion.NavegarA(PageKey.Configuracion);

        Assert.Equal(PageKey.Perfil, navegacion.PaginaActual);
        Assert.IsType<SalirSinGuardarViewModel>(dialogos.Actual);
    }

    private sealed class FabricaPaginasFija(Agrosoft.Desktop.Shared.ViewModels.PageViewModel perfil) : Agrosoft.Desktop.Navigation.Services.IPageFactory
    {
        public Agrosoft.Desktop.Shared.ViewModels.PageViewModel Crear(PageKey pagina, object? parametro = null) =>
            pagina == PageKey.Perfil ? perfil : new ConfiguracionViewModel(Sesiones.Con(Rol.Administrador), new Notificador());
    }
}
