using System.Globalization;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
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

namespace Agrosoft.Desktop.Modules.Activities.ViewModels;

/// <summary>Textos y formatos compartidos de Actividades.</summary>
public static class TextosActividades
{
    private static readonly string[] Meses = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sept", "oct", "nov", "dic"];

    /// <summary>formatActivityDate: "09 ago 2026".</summary>
    public static string Fecha(DateOnly fecha) => $"{fecha.Day:00} {Meses[fecha.Month - 1]} {fecha.Year}";

    public static string Hora(TimeOnly hora) => hora.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>currency: COP con dos decimales.</summary>
    public static string Dinero(decimal valor) => FormatoCo.Moneda(valor);

    public static string Numero(double valor) => FormatoCo.Numero(valor);

    /// <summary>ESTADO de Actividades.tsx.</summary>
    public static EstiloInsignia Estado(EstadoActividad estado) => estado switch
    {
        EstadoActividad.Completada => new("Completada", "#EBF7DE", "#1D5500"),
        EstadoActividad.EnProgreso => new("En progreso", "#EFF6FF", "#1D4ED8"),
        _ => new("Pendiente", "#FFFBEB", "#92400E"),
    };

    /// <summary>Lee un número escrito con coma o punto decimal; vacío o inválido es 0.</summary>
    public static double LeerNumero(string? texto) =>
        double.TryParse((texto ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) ? valor : 0;

    public static bool EnAlcance(Actividad actividad, ContextoCultivo? cultivo) => cultivo is null || actividad.CultivoId == cultivo.CultivoId;
}

/// <summary>Vista de la página: tabla o calendario.</summary>
public enum VistaActividades
{
    Tabla,
    Calendario,
}

/// <summary>Rango del calendario.</summary>
public enum RangoCalendario
{
    Mes,
    Semana,
}

/// <summary>Fila de la tabla de actividades.</summary>
public sealed record FilaActividad(Actividad Actividad)
{
    public string Fecha => TextosActividades.Fecha(Actividad.Fecha);

    public string Nombre => Actividad.Nombre;

    public string Tipo => Actividad.Tipo;

    public string Subtipo => Actividad.Subtipo;

    public string Ubicacion => $"{Actividad.Unidad} · {Actividad.Lote}";

    public string Cultivo => Actividad.Cultivo;

    public string Responsable => Actividad.Responsable;

    public EstiloInsignia Estado => TextosActividades.Estado(Actividad.Estado);

    public string Costo => TextosActividades.Dinero(Actividad.Costo);

    public string Hora => TextosActividades.Hora(Actividad.Hora);
}

/// <summary>Celda del calendario con las actividades del día.</summary>
public sealed record DiaCalendario(DateOnly Fecha, bool FueraDeMes, IReadOnlyList<FilaActividad> Actividades, bool UltimaColumna, bool UltimaFila, bool Semanal)
{
    public int Numero => Fecha.Day;
}

/// <summary>
/// Actividades de campo (Actividades.tsx): encabezado con "Registrar actividad", vista Tabla (filtros por tipo, cultivo y
/// estado en los encabezados, 5 por página) o Calendario (mes o semana) y el detalle de la actividad como pantalla interna.
/// Con un cultivo activo solo se ven sus actividades y el formulario fija ubicación y cultivo.
/// </summary>
public sealed partial class ActividadesViewModel : PageViewModel, IVolverInterno
{
    public const string Todos = "todos";
    public const int TamanoPagina = 5;

    private readonly IActividadesService _servicio;
    private readonly IReservasInventarioService _reservas;
    private readonly IFinanzasService _finanzas;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private readonly ISelectorArchivos _selector;
    private readonly string _usuario;
    private readonly bool _datosReales;
    private IReadOnlyList<Actividad> _enAlcance = [];
    private IReadOnlyList<Actividad> _filtradas = [];

    public ActividadesViewModel(
        IActividadesService servicio, IReservasInventarioService reservas,
        // Solo registra el egreso de demostración del prototipo cuando Actividades es simulado.
        [SoloEnModoSimulado] IFinanzasService finanzas,
        ISessionService sesion, IPermissionService permisos,
        IDialogService dialogos, INotificador notificador, IContextoCultivo contexto, ISelectorArchivos selector,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(PageKey.Actividades))
    {
        _datosReales = origenDatos?.EsSimulado(typeof(IActividadesService)) == false;
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _reservas = reservas;
        _finanzas = finanzas;
        _dialogos = dialogos;
        _notificador = notificador;
        _contexto = contexto;
        _selector = selector;
        var usuario = sesion.SesionActual?.Usuario;
        _usuario = usuario?.NombreCompleto ?? string.Empty;
        var rol = usuario?.Rol;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Actividades, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Actividades, AccionPermiso.Editar);
        PuedeAprobar = rol is { } a && permisos.Puede(a, ModuloSistema.Actividades, AccionPermiso.Aprobar);
    }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeAprobar { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVolverInterno), nameof(EnLista))]
    public partial DetalleActividadViewModel? Detalle { get; private set; }

    public bool EnLista => Detalle is null;

    public bool PuedeVolverInterno => Detalle is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsTabla))]
    public partial VistaActividades Vista { get; set; }

    public bool EsTabla => Vista == VistaActividades.Tabla;

    [ObservableProperty]
    public partial IReadOnlyList<FilaActividad> Filas { get; private set; } = [];

    [ObservableProperty]
    public partial string TextoPaginacion { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PaginaAnteriorCommand), nameof(PaginaSiguienteCommand))]
    public partial int PaginaActual { get; private set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayResultados), nameof(TituloVacio), nameof(TextoVacio), nameof(TextoBotonVacio))]
    public partial bool SinResultados { get; private set; }

    public bool HayResultados => !SinResultados;

    private bool CultivoSinActividades => Cultivo is not null && _enAlcance.Count == 0;

    public string TituloVacio => CultivoSinActividades ? "Este cultivo aún no tiene actividades" : "No se encontraron actividades";

    public string TextoVacio => CultivoSinActividades
        ? $"Las actividades que registres quedarán vinculadas a {Cultivo?.CultivoNombre}."
        : "Prueba ajustando los filtros o registra una nueva actividad.";

    public string TextoBotonVacio => CultivoSinActividades ? "Crear primera actividad" : "Crear actividad";

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesTipo { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesCultivo { get; private set; } = [];

    public IReadOnlyList<OpcionFiltro> OpcionesEstado { get; } =
    [
        new(Todos, "Todos los estados"),
        .. Enum.GetValues<EstadoActividad>().Select(e => new OpcionFiltro(e.ToString(), TextosActividades.Estado(e).Texto)),
    ];

    [ObservableProperty]
    public partial string FiltroTipo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroCultivo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    // ── Calendario ──
    [ObservableProperty]
    public partial RangoCalendario Rango { get; set; }

    [ObservableProperty]
    public partial int Desplazamiento { get; private set; }

    [ObservableProperty]
    public partial string TituloCalendario { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<DiaCalendario> Dias { get; private set; } = [];

    partial void OnFiltroTipoChanged(string value) => Filtrar(reiniciarPagina: true);

    partial void OnFiltroCultivoChanged(string value) => Filtrar(reiniciarPagina: true);

    partial void OnFiltroEstadoChanged(string value) => Filtrar(reiniciarPagina: true);

    partial void OnRangoChanged(RangoCalendario value)
    {
        Desplazamiento = 0;
        ConstruirCalendario();
    }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        await RecargarAsync(cancellationToken);

        // Inventario abre una actividad concreta (agrosoft_open_activity).
        if (Parametro is string id && await _servicio.ObtenerActividadAsync(id, cancellationToken) is { } actividad)
        {
            await AbrirDetalleAsync(actividad);
        }
    }

    public void VolverInterno()
    {
        if (Detalle is null)
        {
            return;
        }

        if (!Detalle.VolverAResumen())
        {
            CerrarDetalle();
        }
    }

    [RelayCommand]
    private async Task AbrirAsync(FilaActividad? fila)
    {
        if (fila is not null)
        {
            await AbrirDetalleAsync(fila.Actividad);
        }
    }

    [RelayCommand]
    private void CerrarDetalle()
    {
        Detalle = null;
        _ = RecargarAsync();
    }

    [RelayCommand]
    private async Task RegistrarAsync()
    {
        if (!PuedeCrear)
        {
            return;
        }

        var insumos = await _servicio.ObtenerInsumosReservablesAsync();
        var herramientas = await _servicio.ObtenerHerramientasReservablesAsync();
        var opciones = await _servicio.ObtenerOpcionesAsync();
        _dialogos.Abrir(new ActividadFormularioViewModel(Cultivo, insumos, herramientas, GuardarNuevaAsync, opciones));
    }

    private bool HayPaginaAnterior() => PaginaActual > 1;

    private bool HayPaginaSiguiente() => PaginaActual < TotalPaginas;

    private int TotalPaginas => Math.Max(1, (int)Math.Ceiling(_filtradas.Count / (double)TamanoPagina));

    [RelayCommand(CanExecute = nameof(HayPaginaAnterior))]
    private void PaginaAnterior()
    {
        PaginaActual = Math.Max(1, PaginaActual - 1);
        Paginar();
    }

    [RelayCommand(CanExecute = nameof(HayPaginaSiguiente))]
    private void PaginaSiguiente()
    {
        PaginaActual = Math.Min(TotalPaginas, PaginaActual + 1);
        Paginar();
    }

    [RelayCommand]
    private void PeriodoAnterior()
    {
        Desplazamiento--;
        ConstruirCalendario();
    }

    [RelayCommand]
    private void PeriodoSiguiente()
    {
        Desplazamiento++;
        ConstruirCalendario();
    }

    private async Task AbrirDetalleAsync(Actividad actividad)
    {
        var detalle = new DetalleActividadViewModel(
            actividad, _servicio, _reservas, _finanzas, _dialogos, _notificador, _selector, _usuario, PuedeEditar, PuedeAprobar, _datosReales);
        await detalle.CargarAsync();
        Detalle = detalle;
    }

    private async Task GuardarNuevaAsync(Actividad actividad, DetalleActividad detalle)
    {
        var creada = await _servicio.RegistrarAsync(actividad, detalle);
        await ReservasInventario.ReservarAsync(_reservas, creada, detalle);
        await RecargarAsync();
        _notificador.Mostrar("Actividad registrada y reservas creadas en Inventario");
    }

    private async Task RecargarAsync(CancellationToken cancellationToken = default)
    {
        var todas = await _servicio.ObtenerActividadesAsync(cancellationToken);
        _enAlcance = todas.Where(a => TextosActividades.EnAlcance(a, Cultivo)).ToList();
        OpcionesTipo = [new(Todos, "Todos los tipos"), .. _enAlcance.Select(a => a.Tipo).Distinct().Select(t => new OpcionFiltro(t, t))];
        OpcionesCultivo = [new(Todos, "Todos los cultivos"), .. _enAlcance.Select(a => a.Cultivo).Distinct().Select(c => new OpcionFiltro(c, c))];
        Filtrar(reiniciarPagina: false);
    }

    private void Filtrar(bool reiniciarPagina)
    {
        _filtradas = _enAlcance
            .Where(a => FiltroTipo == Todos || a.Tipo == FiltroTipo)
            .Where(a => FiltroCultivo == Todos || a.Cultivo == FiltroCultivo)
            .Where(a => FiltroEstado == Todos || a.Estado.ToString() == FiltroEstado)
            .ToList();
        if (reiniciarPagina)
        {
            PaginaActual = 1;
        }

        PaginaActual = Math.Min(PaginaActual, TotalPaginas);
        Paginar();
        ConstruirCalendario();
    }

    private void Paginar()
    {
        Filas = _filtradas.Skip((PaginaActual - 1) * TamanoPagina).Take(TamanoPagina).Select(a => new FilaActividad(a)).ToList();
        TextoPaginacion = $"Mostrando {Filas.Count} de {_filtradas.Count} actividades";
        SinResultados = _filtradas.Count == 0;
        OnPropertyChanged(nameof(TituloVacio));
        OnPropertyChanged(nameof(TextoVacio));
        OnPropertyChanged(nameof(TextoBotonVacio));
        PaginaAnteriorCommand.NotifyCanExecuteChanged();
        PaginaSiguienteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>ActivityCalendar: mes de agosto de 2026 desplazado, 42 celdas desde el lunes; o semana desde el 3 de agosto.</summary>
    private void ConstruirCalendario()
    {
        var baseMes = new DateOnly(2026, 8, 1).AddMonths(Desplazamiento);
        List<DateOnly> fechas;
        if (Rango == RangoCalendario.Mes)
        {
            var primerDia = ((int)baseMes.DayOfWeek + 6) % 7;
            fechas = Enumerable.Range(0, 42).Select(i => baseMes.AddDays(i - primerDia)).ToList();
            var mes = baseMes.ToDateTime(TimeOnly.MinValue).ToString("MMMM 'de' yyyy", FormatoCo.Cultura);
            TituloCalendario = char.ToUpper(mes[0], FormatoCo.Cultura) + mes[1..];
        }
        else
        {
            var inicio = new DateOnly(2026, 8, 3).AddDays(Desplazamiento * 7);
            fechas = Enumerable.Range(0, 7).Select(i => inicio.AddDays(i)).ToList();
            var fin = fechas[^1];
            var nombreMes = fin.ToDateTime(TimeOnly.MinValue).ToString("MMMM", FormatoCo.Cultura);
            TituloCalendario = $"Semana {inicio.Day}–{fin.Day} de {nombreMes}";
        }

        Dias = fechas.Select((f, i) => new DiaCalendario(
            f,
            Rango == RangoCalendario.Mes && f.Month != baseMes.Month,
            _filtradas.Where(a => a.Fecha == f).Select(a => new FilaActividad(a)).ToList(),
            (i + 1) % 7 == 0,
            Rango == RangoCalendario.Semana || i >= 35,
            Rango == RangoCalendario.Semana)).ToList();
    }
}

/// <summary>Reflejo de las reservas de una actividad en Inventario (saveActivityReservation).</summary>
public static class ReservasInventario
{
    public static async Task ReservarAsync(IReservasInventarioService reservas, Actividad actividad, DetalleActividad detalle)
    {
        ArgumentNullException.ThrowIfNull(reservas);
        ArgumentNullException.ThrowIfNull(actividad);
        ArgumentNullException.ThrowIfNull(detalle);
        if (actividad.Estado == EstadoActividad.Completada)
        {
            return;
        }

        var estado = actividad.Estado == EstadoActividad.EnProgreso ? "En uso" : "Reservado";
        var nombre = $"{actividad.Nombre} – {actividad.Lote}";
        await reservas.ReservarAsync(
            detalle.Insumos.Where(i => i.Reservado > 0).Select(i => new ReservaInsumo(
                i.Nombre, i.Reservado, i.Reservado + i.DisponibleDespues, i.Unidad, i.Almacen, nombre, actividad.Responsable, actividad.Fecha, estado,
                (decimal)i.Reservado * i.CostoUnitario, actividad.Id)),
            detalle.Herramientas.Where(h => h.Unidades > 0).Select(h => new ReservaHerramienta(
                h.Nombre, h.Unidades, Math.Max(h.Unidades, 1), h.Horas, h.Almacen, nombre, actividad.Responsable, actividad.Fecha, estado, actividad.Id)));
    }
}
