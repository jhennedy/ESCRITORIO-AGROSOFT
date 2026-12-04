using Agrosoft.Core.Auth;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Administrador;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Aprendiz;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Tecnico;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Shared.Messages;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels;

/// <summary>
/// Dashboard por rol, igual que Dashboard.tsx del prototipo:
/// administrador → panel de sensores; encargado técnico → resumen y cosechas; aprendiz → tareas y alertas.
/// </summary>
public sealed partial class DashboardViewModel : PageViewModel, IDisposable
{
    private readonly ISessionService _sessionService;
    private readonly IDashboardService _dashboardService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<DashboardViewModel> _logger;
    private readonly IMessenger? _messenger;
    private CancellationTokenSource? _enVivo;

    /// <summary>Cada cuánto se refresca el panel de sensores del administrador (con datos reales).</summary>
    public static TimeSpan IntervaloEnVivo { get; set; } = TimeSpan.FromSeconds(10);

    public DashboardViewModel(
        ISessionService sessionService,
        IDashboardService dashboardService,
        INavigationService navigationService,
        ILogger<DashboardViewModel> logger,
        IMessenger? messenger = null)
        : base(PageCatalog.Obtener(PageKey.Dashboard))
    {
        _messenger = messenger;
        _sessionService = sessionService;
        _dashboardService = dashboardService;
        _navigationService = navigationService;
        _logger = logger;
    }

    /// <summary>
    /// Dashboard del rol: DashboardAdministradorViewModel, DashboardTecnicoViewModel o DashboardAprendizViewModel.
    /// DashboardView elige la vista de cada rol según este tipo.
    /// </summary>
    [ObservableProperty]
    public partial object? Panel { get; private set; }

    // EstaCargando se hereda de PageViewModel.

    [ObservableProperty]
    public partial string? MensajeError { get; private set; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var usuario = _sessionService.SesionActual?.Usuario;
        if (usuario is null)
        {
            return;
        }

        EstaCargando = true;
        MensajeError = null;
        try
        {
            Panel = usuario.Rol switch
            {
                Rol.Administrador => await CargarSensoresAsync(cancellationToken),
                Rol.Tecnico => new DashboardTecnicoViewModel(await _dashboardService.ObtenerResumenTecnicoAsync(usuario, cancellationToken)),
                Rol.Aprendiz => new DashboardAprendizViewModel(await _dashboardService.ObtenerResumenAprendizAsync(usuario, cancellationToken)),
                _ => null,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Se salió de la página antes de terminar la carga.
        }
        catch (Exception ex)
        {
            LogErrorCarga(_logger, ex);
            MensajeError = "No se pudo cargar el resumen del Dashboard. Intenta de nuevo más tarde.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    private async Task<DashboardAdministradorViewModel> CargarSensoresAsync(CancellationToken cancellationToken)
    {
        var resumen = await _dashboardService.ObtenerResumenSensoresAsync(cancellationToken);
        if (!resumen.EsDemostracion)
        {
            _messenger?.Send(EstadoEncabezado(resumen));
            IniciarEnVivo();
        }

        return new DashboardAdministradorViewModel(resumen);
    }

    /// <summary>Estado de los sensores para la barra superior.</summary>
    internal static EstadoSensoresMessage EstadoEncabezado(ResumenSensores resumen)
    {
        var c = resumen.Conexion;
        var cultura = CultureInfo.GetCultureInfo("es-CO");
        if (c.Total == 0)
        {
            return new("Sin sensores", "Regístralos en Sensores IoT", false);
        }

        if (c.EnLinea > 0)
        {
            var hora = resumen.UltimaLectura?.ToLocalTime().ToString("hh:mm:ss tt", cultura) ?? "sin lecturas";
            return new("En línea", $"{c.EnLinea} de {c.Total} sensores · {hora}", true);
        }

        return new("Sin conexión", resumen.UltimaLectura is { } u
            ? $"Última lectura: {u.ToLocalTime().ToString("dd/MM/yyyy hh:mm tt", cultura)}"
            : "Sin lecturas aún", false);
    }

    /// <summary>Panel del administrador con datos reales: se refresca solo mientras la página esté abierta.</summary>
    private void IniciarEnVivo()
    {
        if (_enVivo is not null || IntervaloEnVivo <= TimeSpan.Zero)
        {
            return;
        }

        _enVivo = new CancellationTokenSource();
        _ = RefrescarEnVivoAsync(_enVivo.Token);
    }

    private async Task RefrescarEnVivoAsync(CancellationToken token)
    {
        using var temporizador = new PeriodicTimer(IntervaloEnVivo);
        try
        {
            while (await temporizador.WaitForNextTickAsync(token))
            {
                try
                {
                    var resumen = await _dashboardService.ObtenerResumenSensoresAsync(token);
                    _messenger?.Send(EstadoEncabezado(resumen));
                    Panel = new DashboardAdministradorViewModel(resumen, (Panel as DashboardAdministradorViewModel)?.Seleccionada?.Variable);
                }
                catch (ServicioDatosException)
                {
                    // Fallo pasajero: se reintenta en el siguiente ciclo.
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        _enVivo?.Cancel();
        _enVivo?.Dispose();
        _enVivo = null;
    }

    [RelayCommand]
    private void AbrirModulo(PageKey pagina) => _navigationService.NavegarA(pagina);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error al cargar el Dashboard.")]
    private static partial void LogErrorCarga(ILogger logger, Exception exception);
}
