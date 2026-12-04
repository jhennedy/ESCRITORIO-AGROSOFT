using Agrosoft.Core.Auth;
using Agrosoft.Core.Notifications;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Messages;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace Agrosoft.Desktop.Modules.General.ViewModels;

/// <summary>Tarjeta de una notificación con sus textos y colores (TIPO de Notificaciones.tsx).</summary>
public sealed record TarjetaNotificacion(Notificacion Notificacion)
{
    public string Id => Notificacion.Id;

    public string Titulo => Notificacion.Titulo;

    public string Descripcion => Notificacion.Descripcion;

    public string Fecha => Notificacion.Fecha;

    public bool Leida => Notificacion.Leida;

    public string Icono => Notificacion.Tipo switch
    {
        TipoNotificacion.Incidencia => "TriangleAlert",
        TipoNotificacion.Tratamiento => "Beaker",
        TipoNotificacion.Inventario => "Package",
        TipoNotificacion.Sensor => "Radio",
        _ => "ClipboardList",
    };

    public Shared.Controls.EstiloInsignia Tipo => Notificacion.Tipo switch
    {
        TipoNotificacion.Incidencia => new("Incidencia", "#FFF5F5", "#DC2626"),
        TipoNotificacion.Tratamiento => new("Tratamiento", "#FFFBEB", "#92400E"),
        TipoNotificacion.Inventario => new("Inventario", "#FDF4FF", "#702779"),
        TipoNotificacion.Sensor => new("Sensor", "#EFF9FA", "#28727C"),
        _ => new("Tarea", "#EFF6FF", "#1D4ED8"),
    };

    public Shared.Controls.EstiloInsignia Urgencia => Notificacion.Urgencia switch
    {
        UrgenciaNotificacion.Critica => new("CRITICA", "#FFF5F5", "#DC2626"),
        UrgenciaNotificacion.Alta => new("ALTA", "#FFFBEB", "#92400E"),
        _ => new("NORMAL", "#F8F9F9", "#9FA1A2"),
    };
}

/// <summary>
/// Notificaciones (Notificaciones.tsx): resumen "N sin leer · M notificaciones en total", "Marcar todas como leídas",
/// filtros por tipo y estado de lectura, y tarjetas que se marcan como leídas al hacer clic.
/// </summary>
public sealed partial class NotificacionesViewModel : PageViewModel
{
    public const string Todos = "todos";

    private readonly INotificacionesService _servicio;
    private readonly IMessenger _messenger;
    private readonly Usuario? _usuario;
    private IReadOnlyList<Notificacion> _notificaciones = [];

    public NotificacionesViewModel(INotificacionesService servicio, ISessionService sesion, IMessenger messenger)
        : base(PageCatalog.Obtener(PageKey.Notificaciones))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _servicio = servicio;
        _messenger = messenger;
        _usuario = sesion.SesionActual?.Usuario;
    }

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesTipo { get; } =
    [
        new(Todos, "Todos los tipos"),
        new(nameof(TipoNotificacion.Incidencia), "Incidencias"),
        new(nameof(TipoNotificacion.Tratamiento), "Tratamientos"),
        new(nameof(TipoNotificacion.Inventario), "Inventario"),
        new(nameof(TipoNotificacion.Sensor), "Sensores"),
        new(nameof(TipoNotificacion.Tarea), "Tareas"),
    ];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesLectura { get; } =
        [new(Todos, "Todas"), new("no_leidas", "Sin leer"), new("leidas", "Leídas")];

    [ObservableProperty]
    public partial string FiltroTipo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroLectura { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinNotificaciones))]
    public partial IReadOnlyList<TarjetaNotificacion> Tarjetas { get; private set; } = [];

    public bool SinNotificaciones => Tarjetas.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayNoLeidas), nameof(TextoNoLeidas))]
    public partial int NoLeidas { get; private set; }

    [ObservableProperty]
    public partial int Total { get; private set; }

    public bool HayNoLeidas => NoLeidas > 0;

    public string TextoNoLeidas => $"{NoLeidas} sin leer";

    partial void OnFiltroTipoChanged(string value) => Filtrar();

    partial void OnFiltroLecturaChanged(string value) => Filtrar();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (_usuario is null)
        {
            return;
        }

        _notificaciones = await _servicio.ObtenerAsync(_usuario, cancellationToken);
        Filtrar();
    }

    [RelayCommand]
    private async Task MarcarLeidaAsync(TarjetaNotificacion? tarjeta)
    {
        if (tarjeta is null || tarjeta.Leida)
        {
            return;
        }

        await _servicio.MarcarLeidaAsync(tarjeta.Id);
        await RecargarAsync();
    }

    [RelayCommand]
    private async Task MarcarTodasAsync()
    {
        if (_usuario is null)
        {
            return;
        }

        await _servicio.MarcarTodasLeidasAsync(_usuario);
        await RecargarAsync();
    }

    private async Task RecargarAsync()
    {
        await CargarAsync();
        _messenger.Send(new NotificacionesActualizadasMessage());
    }

    private void Filtrar()
    {
        NoLeidas = _notificaciones.Count(n => !n.Leida);
        Total = _notificaciones.Count;
        Tarjetas = _notificaciones.Where(n =>
                (FiltroTipo == Todos || n.Tipo.ToString() == FiltroTipo)
                && (FiltroLectura == Todos || (FiltroLectura == "no_leidas" ? !n.Leida : n.Leida)))
            .Select(n => new TarjetaNotificacion(n)).ToList();
    }
}
