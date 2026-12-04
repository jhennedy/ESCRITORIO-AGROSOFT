using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>Vista del calendario: cuadrícula del mes o lista de tareas.</summary>
public enum VistaCalendario
{
    Mes,
    Lista,
}

/// <summary>
/// Calendario y Tareas (Calendario.tsx): 4 indicadores por estado que filtran, navegación por meses de 2026,
/// vista Mes / Lista, filtro por estado y CRUD de tareas con los permisos del módulo Territorio
/// (crear y editar: Administrador y Encargado técnico; eliminar: Administrador).
/// </summary>
public sealed partial class CalendarioViewModel : PageViewModel
{
    /// <summary>El prototipo muestra 2026 y abre en agosto, con el día 10 resaltado como "hoy".</summary>
    public const int Anio = 2026;
    public const int DiaResaltado = 10;

    private static readonly string[] Meses =
        ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];

    private readonly ITareasService _servicio;
    private readonly INotificador _notificador;
    private readonly IDialogService _dialogos;
    private IReadOnlyList<Tarea> _tareas = [];

    public CalendarioViewModel(
        ITareasService servicio,
        ISessionService sesion,
        IPermissionService permisos,
        INotificador notificador,
        IDialogService dialogos)
        : base(PageCatalog.Obtener(PageKey.Calendario))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _notificador = notificador;
        _dialogos = dialogos;
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Territorio, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Territorio, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Territorio, AccionPermiso.Eliminar);
        Mes = 8;
        Construir();
    }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    /// <summary>Opciones del selector de estado: "Todos" (null) y los 4 estados.</summary>
    public IReadOnlyList<KeyValuePair<EstadoTarea?, string>> OpcionesEstado { get; } =
    [
        KeyValuePair.Create<EstadoTarea?, string>(null, "Todos"),
        .. Enum.GetValues<EstadoTarea>().Select(e => KeyValuePair.Create<EstadoTarea?, string>(e, EstilosTarea.Estado(e).Texto)),
    ];

    /// <summary>Mes mostrado, de 1 a 12.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloMes))]
    [NotifyCanExecuteChangedFor(nameof(MesAnteriorCommand), nameof(MesSiguienteCommand))]
    public partial int Mes { get; private set; }

    public string TituloMes => $"{Meses[Mes - 1]} {Anio}";

    [ObservableProperty]
    public partial VistaCalendario Vista { get; set; }

    /// <summary>Estado filtrado, o null para "Todos". Solo afecta a la vista Lista, como en el prototipo.</summary>
    [ObservableProperty]
    public partial EstadoTarea? FiltroEstado { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<IndicadorTarea> Indicadores { get; private set; } = [];

    /// <summary>Celdas del mes: huecos iniciales (Dia = null) y un elemento por día.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CeldaCalendario> Celdas { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListaVacia))]
    public partial IReadOnlyList<FilaTarea> Lista { get; private set; } = [];

    public bool ListaVacia => Lista.Count == 0;

    partial void OnMesChanged(int value) => Construir();

    partial void OnFiltroEstadoChanged(EstadoTarea? value) => Construir();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _tareas = await _servicio.ObtenerTareasAsync(cancellationToken);
        Construir();
    }

    private bool HayMesAnterior() => Mes > 1;

    private bool HayMesSiguiente() => Mes < 12;

    [RelayCommand(CanExecute = nameof(HayMesAnterior))]
    private void MesAnterior() => Mes = Math.Max(1, Mes - 1);

    [RelayCommand(CanExecute = nameof(HayMesSiguiente))]
    private void MesSiguiente() => Mes = Math.Min(12, Mes + 1);

    /// <summary>Clic en un indicador: filtra por ese estado, o quita el filtro si ya estaba activo.</summary>
    [RelayCommand]
    private void AlternarFiltro(IndicadorTarea? indicador)
    {
        if (indicador is not null)
        {
            FiltroEstado = FiltroEstado == indicador.Estado ? null : indicador.Estado;
        }
    }

    [RelayCommand]
    private void VerTarea(Tarea? tarea)
    {
        if (tarea is null)
        {
            return;
        }

        _dialogos.Abrir(new DetalleTareaViewModel(tarea, PuedeEditar, PuedeEliminar, EditarDesdeDetalle, EliminarDesdeDetalleAsync));
    }

    [RelayCommand]
    private void NuevaTarea()
    {
        if (PuedeCrear)
        {
            _dialogos.Abrir(new TareaFormularioViewModel(_servicio.Unidades, _servicio.Responsables, null, DateOnly.FromDateTime(DateTime.Today), GuardarAsync));
        }
    }

    [RelayCommand]
    private void EditarTarea(Tarea? tarea)
    {
        if (PuedeEditar && tarea is not null)
        {
            _dialogos.Abrir(new TareaFormularioViewModel(_servicio.Unidades, _servicio.Responsables, tarea, DateOnly.FromDateTime(DateTime.Today), GuardarAsync));
        }
    }

    [RelayCommand]
    private async Task EliminarTareaAsync(Tarea? tarea)
    {
        if (PuedeEliminar && tarea is not null)
        {
            await ConfirmarYEliminarAsync(tarea);
        }
    }

    private void EditarDesdeDetalle(Tarea tarea) => EditarTarea(tarea);

    private Task<bool> EliminarDesdeDetalleAsync(Tarea tarea) => ConfirmarYEliminarAsync(tarea);

    private async Task<bool> ConfirmarYEliminarAsync(Tarea tarea)
    {
        if (!await _dialogos.ConfirmarAsync("¿Eliminar tarea?", "Esta acción no se puede deshacer."))
        {
            return false;
        }

        await _servicio.EliminarTareaAsync(tarea.Id);
        await CargarAsync();
        _notificador.Mostrar("Tarea eliminada");
        return true;
    }

    private async Task GuardarAsync(Tarea tarea)
    {
        var esNueva = string.IsNullOrEmpty(tarea.Id);
        await _servicio.GuardarTareaAsync(tarea);
        await CargarAsync();
        _notificador.Mostrar(esNueva ? "Tarea creada correctamente" : "Tarea actualizada correctamente");
    }

    private void Construir()
    {
        Indicadores = Enum.GetValues<EstadoTarea>()
            .Select(e => new IndicadorTarea(e, EstilosTarea.Estado(e), _tareas.Count(t => t.Estado == e).ToString(FormatoCo.Cultura), FiltroEstado == e))
            .ToList();

        var primero = new DateOnly(Anio, Mes, 1);
        var celdas = new List<CeldaCalendario>();
        celdas.AddRange(Enumerable.Range(0, (int)primero.DayOfWeek).Select(_ => CeldaCalendario.Vacia));
        for (var dia = 1; dia <= DateTime.DaysInMonth(Anio, Mes); dia++)
        {
            var fecha = new DateOnly(Anio, Mes, dia);
            var delDia = _tareas.Where(t => t.Fecha == fecha).ToList();
            celdas.Add(new CeldaCalendario(
                dia,
                dia == DiaResaltado,
                delDia.Take(2).Select(t => new FilaTarea(t)).ToList(),
                delDia.Count > 2 ? $"+{delDia.Count - 2} más" : null));
        }

        Celdas = celdas;
        Lista = _tareas.Where(t => FiltroEstado is null || t.Estado == FiltroEstado).Select(t => new FilaTarea(t)).ToList();
    }
}

/// <summary>Colores de PRIORIDAD y ESTADO de Calendario.tsx.</summary>
public static class EstilosTarea
{
    public static EstiloInsignia Estado(EstadoTarea estado) => estado switch
    {
        EstadoTarea.Pendiente => new("Pendiente", "#FFFBEB", "#92400E"),
        EstadoTarea.EnProgreso => new("En progreso", "#EFF6FF", "#1D4ED8"),
        EstadoTarea.Completada => new("Completada", "#DCFCE7", "#15803D"),
        _ => new("Vencida", "#FFF5F5", "#DC2626"),
    };

    public static string IconoEstado(EstadoTarea estado) => estado switch
    {
        EstadoTarea.Pendiente => "Clock",
        EstadoTarea.EnProgreso => "RefreshCw",
        EstadoTarea.Completada => "CircleCheck",
        _ => "CircleX",
    };

    public static EstiloInsignia Prioridad(PrioridadTareaCalendario prioridad) => prioridad switch
    {
        PrioridadTareaCalendario.Baja => new("Baja", "#DCFCE7", "#15803D"),
        PrioridadTareaCalendario.Media => new("Media", "#FFFBEB", "#92400E"),
        _ => new("Alta", "#FFF5F5", "#DC2626"),
    };
}

/// <summary>Indicador por estado (tarjeta superior). Activo = filtro aplicado.</summary>
public sealed record IndicadorTarea(EstadoTarea Estado, EstiloInsignia Estilo, string Cantidad, bool Activo)
{
    public string Icono => EstilosTarea.IconoEstado(Estado);

    /// <summary>Borde del indicador activo: el color del estado al 25 % (v.color + '40').</summary>
    public string BordeActivo => "#40" + Estilo.Tinta.TrimStart('#');
}

/// <summary>Día de la cuadrícula del mes.</summary>
public sealed record CeldaCalendario(int? Dia, bool EsHoy, IReadOnlyList<FilaTarea> Tareas, string? Mas)
{
    public static CeldaCalendario Vacia { get; } = new(null, false, [], null);
}

/// <summary>Tarea con sus textos y colores ya resueltos (vista Lista, chips del mes y detalle).</summary>
public sealed record FilaTarea(Tarea Tarea)
{
    public EstiloInsignia Estado => EstilosTarea.Estado(Tarea.Estado);

    public EstiloInsignia Prioridad => EstilosTarea.Prioridad(Tarea.Prioridad);

    public string Icono => EstilosTarea.IconoEstado(Tarea.Estado);

    /// <summary>"2026-08-10 07:00", como muestra el prototipo.</summary>
    public string FechaHora => $"{FormatoCo.FechaIso(Tarea.Fecha)} {FormatoCo.Hora(Tarea.Hora)}";
}
