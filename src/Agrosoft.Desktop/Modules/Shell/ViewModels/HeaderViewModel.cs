using Agrosoft.Core.Auth;
using Agrosoft.Core.Notifications;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Shell.Messages;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Messages;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>Barra superior: título, ruta, botón Volver, notificaciones y menú de usuario.</summary>
public sealed partial class HeaderViewModel : ViewModelBase, IDisposable
{
    private readonly INavigationService _navigationService;
    private readonly IMessenger _messenger;
    private readonly INotificacionesService _notificaciones;
    private readonly ISessionService _sessionService;
    private Usuario? _usuario;
    private readonly Rol? _rol;

    public HeaderViewModel(
        INavigationService navigationService,
        ISessionService sessionService,
        INotificacionesService notificaciones,
        IMessenger messenger)
    {
        ArgumentNullException.ThrowIfNull(sessionService);
        _navigationService = navigationService;
        _notificaciones = notificaciones;
        _messenger = messenger;

        _sessionService = sessionService;
        var usuario = sessionService.SesionActual?.Usuario;
        RolVisible = usuario?.Rol.ANombreVisible() ?? string.Empty;
        _rol = usuario?.Rol;
        MostrarUsuario(usuario);
        sessionService.UsuarioActualizado += AlActualizarUsuario;

        _navigationService.Navegado += AlNavegar;
        _messenger.Register<HeaderViewModel, NotificacionesActualizadasMessage>(this, static (receptor, mensaje) => receptor.CargarNotificacionesAsync().ConfigureAwait(false));
        _messenger.Register<HeaderViewModel, EstadoSensoresMessage>(this, static (receptor, mensaje) => receptor.MostrarEstadoSensoresDe(mensaje));
        ActualizarTitulo();
    }

    [ObservableProperty]
    public partial string NombreCompleto { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Iniciales { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Correo { get; private set; } = string.Empty;

    public string RolVisible { get; }

    /// <summary>Contador rojo de la campana; se oculta cuando es 0 (unreadCount de Layout.tsx).</summary>
    [ObservableProperty]
    public partial int NotificacionesNoLeidas { get; private set; }

    /// <summary>Carga el contador de notificaciones sin leer. Si falla, la campana se muestra sin contador.</summary>
    public async Task CargarNotificacionesAsync(CancellationToken cancellationToken = default)
    {
        if (_usuario is null)
        {
            return;
        }

        try
        {
            NotificacionesNoLeidas = await _notificaciones.ContarNoLeidasAsync(_usuario, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            NotificacionesNoLeidas = 0;
        }
    }

    [ObservableProperty]
    public partial string Titulo { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Ruta { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool PuedeVolver { get; private set; }

    [ObservableProperty]
    public partial bool MenuUsuarioAbierto { get; set; }

    /// <summary>
    /// Estado de la conexión con los sensores ("Conectando... / Sin lecturas aún"), visible solo en el
    /// Dashboard del administrador, igual que en el prototipo.
    /// </summary>
    [ObservableProperty]
    public partial bool MostrarEstadoSensores { get; private set; }

    /// <summary>Texto principal del estado de los sensores (el del prototipo hasta que el Dashboard informa el real).</summary>
    [ObservableProperty]
    public partial string TituloSensores { get; private set; } = "Conectando...";

    [ObservableProperty]
    public partial string DetalleSensores { get; private set; } = "Sin lecturas aún";

    /// <summary>Punto verde si hay sensores en línea; gris si no.</summary>
    [ObservableProperty]
    public partial bool SensoresEnLinea { get; private set; }

    private void MostrarEstadoSensoresDe(EstadoSensoresMessage estado)
    {
        TituloSensores = estado.Titulo;
        DetalleSensores = estado.Detalle;
        SensoresEnLinea = estado.EnLinea;
    }

    [RelayCommand]
    private void Volver()
    {
        if (_navigationService.VistaActual is IVolverInterno { PuedeVolverInterno: true } interna)
        {
            interna.VolverInterno();
            return;
        }

        _navigationService.Volver();
    }

    [RelayCommand]
    private void IrA(PageKey pagina)
    {
        MenuUsuarioAbierto = false;
        _navigationService.NavegarA(pagina);
    }

    [RelayCommand]
    private void AlternarMenuUsuario() => MenuUsuarioAbierto = !MenuUsuarioAbierto;

    [RelayCommand]
    private void SolicitarCierreSesion()
    {
        MenuUsuarioAbierto = false;
        _messenger.Send(new CierreSesionSolicitadoMessage());
    }

    public void Dispose()
    {
        _navigationService.Navegado -= AlNavegar;
        if (_paginaInterna is not null)
        {
            _paginaInterna.PropertyChanged -= AlCambiarPaginaInterna;
        }

        _sessionService.UsuarioActualizado -= AlActualizarUsuario;
        _messenger.UnregisterAll(this);
    }

    private IVolverInterno? _paginaInterna;

    private void AlNavegar(object? sender, EventArgs e)
    {
        if (_paginaInterna is not null)
        {
            _paginaInterna.PropertyChanged -= AlCambiarPaginaInterna;
        }

        _paginaInterna = _navigationService.VistaActual as IVolverInterno;
        if (_paginaInterna is not null)
        {
            _paginaInterna.PropertyChanged += AlCambiarPaginaInterna;
        }

        ActualizarTitulo();
    }

    private void AlCambiarPaginaInterna(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IVolverInterno.PuedeVolverInterno))
        {
            ActualizarTitulo();
        }
    }

    /// <summary>Mi Perfil cambió nombre o correo: el menú de usuario los muestra al instante.</summary>
    private void AlActualizarUsuario(object? sender, EventArgs e) => MostrarUsuario(_sessionService.SesionActual?.Usuario);

    private void MostrarUsuario(Usuario? usuario)
    {
        _usuario = usuario;
        NombreCompleto = usuario?.NombreCompleto ?? string.Empty;
        Iniciales = usuario?.Iniciales ?? string.Empty;
        Correo = usuario?.Correo ?? string.Empty;
    }

    private void ActualizarTitulo()
    {
        var titulo = _navigationService.VistaActual?.Titulo ?? PageCatalog.Obtener(PageKey.Dashboard).Titulo;
        Titulo = titulo;
        Ruta = $"Inicio / {titulo}";
        PuedeVolver = _navigationService.PuedeVolver || _paginaInterna is { PuedeVolverInterno: true };
        MostrarEstadoSensores = _rol == Rol.Administrador
            && (_navigationService.PaginaActual ?? PageKey.Dashboard) == PageKey.Dashboard;
    }
}
