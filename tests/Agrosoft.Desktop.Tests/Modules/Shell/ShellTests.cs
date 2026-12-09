using Agrosoft.Core.Assistant;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Infrastructure.Assistant;
using Agrosoft.Infrastructure.Dashboard;
using Agrosoft.Infrastructure.Notifications;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Tests.Modules.Shell;

/// <summary>Barra superior y asistente virtual del Shell (Layout.tsx y ChatAssistant.tsx).</summary>
public class ShellTests
{
    private static NavigationService CrearNavegacion(ISessionService sesion) =>
        (NavigationService)new ServiceCollection()
            .AddSingleton(sesion)
            .AddSingleton<IPermissionService, PermissionService>()
            .AddLogging()
            .AddSingleton<IDashboardService, DemoDashboardService>()
            .AddSingleton<IPageFactory, PageFactory>()
            .AddSingleton<INavigationService, NavigationService>()
            .AddPagina<DashboardViewModel>(PageKey.Dashboard)
            .BuildServiceProvider()
            .GetRequiredService<INavigationService>();

    [Theory]
    [InlineData(Rol.Administrador, PageKey.Dashboard, true)]
    [InlineData(Rol.Administrador, PageKey.Inventario, false)]
    [InlineData(Rol.Tecnico, PageKey.Dashboard, false)]
    public void Header_EstadoDeSensores_SoloEnElDashboardDelAdministrador(Rol rol, PageKey pagina, bool visible)
    {
        var sesion = Sesiones.Con(rol);
        var navegacion = CrearNavegacion(sesion);
        using var header = new HeaderViewModel(navegacion, sesion, new DemoNotificacionesService(), new WeakReferenceMessenger());

        navegacion.NavegarA(pagina);

        Assert.Equal(visible, header.MostrarEstadoSensores);
    }

    [Fact]
    public async Task Header_MuestraLasNotificacionesSinLeerDelPrototipo()
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        using var header = new HeaderViewModel(CrearNavegacion(sesion), sesion, new DemoNotificacionesService(), new WeakReferenceMessenger());
        Assert.Equal(0, header.NotificacionesNoLeidas);

        await header.CargarNotificacionesAsync();

        Assert.Equal(3, header.NotificacionesNoLeidas);
    }

    [Fact]
    public async Task Asistente_RespondeConElMensajeSimuladoYLimpiaElBorrador()
    {
        var asistente = new AsistenteViewModel(new DemoAsistenteService());
        Assert.False(asistente.EnviarCommand.CanExecute(null));

        asistente.AlternarCommand.Execute(null);
        asistente.Borrador = "  ¿Cómo registro una cosecha?  ";
        await asistente.EnviarCommand.ExecuteAsync(null);

        Assert.True(asistente.EstaAbierto);
        Assert.Equal(3, asistente.Mensajes.Count);
        Assert.Equal(new MensajeChat(true, "¿Cómo registro una cosecha?"), asistente.Mensajes[1]);
        Assert.Equal(DemoAsistenteService.RespuestaSimulada, asistente.Mensajes[2].Texto);
        Assert.Equal(string.Empty, asistente.Borrador);
    }

    [Fact]
    public async Task Asistente_EnviaLaPreguntaAlServicioYMuestraSuRespuesta()
    {
        var servicio = new AsistenteFalso(_ => Task.FromResult("El tomate no necesita riego hoy."));
        var asistente = new AsistenteViewModel(servicio);

        asistente.Borrador = " ¿Riego el tomate? ";
        await asistente.EnviarCommand.ExecuteAsync(null);

        Assert.Equal("¿Riego el tomate?", servicio.UltimaPregunta);
        Assert.Equal("El tomate no necesita riego hoy.", asistente.Mensajes[^1].Texto);
        Assert.DoesNotContain(asistente.Mensajes, m => m.Texto == AsistenteViewModel.MensajeEscribiendo);
        Assert.False(asistente.EstaEsperando);
    }

    [Fact]
    public async Task Asistente_MientrasEsperaMuestraEscribiendoYNoDejaEnviarOtra()
    {
        var pendiente = new TaskCompletionSource<string>();
        var asistente = new AsistenteViewModel(new AsistenteFalso(_ => pendiente.Task));

        asistente.Borrador = "hola";
        var envio = asistente.EnviarCommand.ExecuteAsync(null);

        Assert.True(asistente.EstaEsperando);
        Assert.Equal(AsistenteViewModel.MensajeEscribiendo, asistente.Mensajes[^1].Texto);
        asistente.Borrador = "otra";
        Assert.False(asistente.EnviarCommand.CanExecute(null));

        pendiente.SetResult("Hola, ¿en qué te ayudo?");
        await envio;

        Assert.Equal("Hola, ¿en qué te ayudo?", asistente.Mensajes[^1].Texto);
        Assert.True(asistente.EnviarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Asistente_SiFallaElServidorMuestraElMensajeDeError()
    {
        var asistente = new AsistenteViewModel(new AsistenteFalso(_ => throw new ServicioDatosException(ErroresDatos.TiempoAgotado)));

        asistente.Borrador = "hola";
        await asistente.EnviarCommand.ExecuteAsync(null);

        Assert.Equal(ErroresDatos.TiempoAgotado.Mensaje, asistente.Mensajes[^1].Texto);
        Assert.False(asistente.EstaEsperando);
    }

    private sealed class AsistenteFalso(Func<string, Task<string>> responder) : IAsistenteService
    {
        public string? UltimaPregunta { get; private set; }

        public Task<string> EnviarAsync(string mensaje, CancellationToken cancellationToken = default)
        {
            UltimaPregunta = mensaje;
            return responder(mensaje);
        }
    }

    [Fact]
    public void Header_MuestraElEstadoRealDeLosSensores()
    {
        var sesion = Sesiones.Con(Rol.Administrador);
        var mensajero = new WeakReferenceMessenger();
        using var header = new HeaderViewModel(CrearNavegacion(sesion), sesion, new DemoNotificacionesService(), mensajero);
        Assert.Equal(("Conectando...", "Sin lecturas aún", false), (header.TituloSensores, header.DetalleSensores, header.SensoresEnLinea));

        mensajero.Send(new Agrosoft.Desktop.Shared.Messages.EstadoSensoresMessage("En línea", "12 de 12 sensores · 02:17:12 a. m.", true));

        Assert.Equal(("En línea", "12 de 12 sensores · 02:17:12 a. m.", true), (header.TituloSensores, header.DetalleSensores, header.SensoresEnLinea));
    }
}
