using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// "Agregar cultivo" (CropFormScreen de DetalleUnidad.tsx). Solo lotes activos y sublotes activos del lote elegido.
/// Si viene del aviso "Sublote guardado", lote y sublote llegan fijados y bloqueados.
/// El costo total empieza en $ 0,00: se acumula con las actividades del cultivo.
/// </summary>
public sealed partial class CultivoFormularioViewModel : ViewModelBase
{
    private readonly UnidadProductiva _unidad;
    private readonly IReadOnlyList<Sublote> _sublotes;
    private readonly Func<Cultivo, Task> _alGuardar;
    private readonly Action _alCancelar;

    public CultivoFormularioViewModel(
        UnidadProductiva unidad,
        IReadOnlyList<Lote> lotes,
        IReadOnlyList<Sublote> sublotes,
        IReadOnlyList<PersonaResponsable> encargados,
        string? loteInicialId,
        string? subloteInicialId,
        DateOnly hoy,
        Func<Cultivo, Task> alGuardar,
        Action alCancelar)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(lotes);
        _unidad = unidad;
        _sublotes = sublotes;
        _alGuardar = alGuardar;
        _alCancelar = alCancelar;
        LotesActivos = lotes.Where(l => l.Estado == EstadoArea.Activo).ToList();
        Encargados = [new PersonaResponsable(string.Empty, "Sin asignar"), .. encargados];
        Bloqueado = loteInicialId is not null && subloteInicialId is not null;
        Nombre = string.Empty;
        Descripcion = string.Empty;
        Tipo = TiposCultivo.Todos[0];
        FechaSiembra = hoy.ToDateTime(TimeOnly.MinValue);
        EncargadoId = string.Empty;
        LoteId = loteInicialId ?? LotesActivos.FirstOrDefault()?.Id;
        SubloteId = subloteInicialId ?? string.Empty;
    }

    public string Titulo => "Agregar cultivo";

    public string Subtitulo => $"Unidad productiva: {_unidad.Nombre}";

    public string AyudaLote => $"Lotes de la unidad {_unidad.Nombre}.";

    public IReadOnlyList<string> Tipos => TiposCultivo.Todos;

    /// <summary>ESTADOS_CULTIVO: valor y texto ("Activo", "En desarrollo", "Finalizado", "Cancelado").</summary>
    public IReadOnlyList<KeyValuePair<EstadoCultivo, string>> Estados { get; } =
        Enum.GetValues<EstadoCultivo>().Select(e => KeyValuePair.Create(e, EstilosTerritorio.Cultivo(e).Texto)).ToList();

    public IReadOnlyList<Lote> LotesActivos { get; }

    /// <summary>"Sin sublote" seguido de los sublotes activos del lote elegido.</summary>
    public IReadOnlyList<Sublote> SublotesDisponibles =>
    [
        new(string.Empty, LoteId ?? string.Empty, "Sin sublote", EstadoArea.Activo, string.Empty, [], 0, new PuntoGeografico(0, 0)),
        .. _sublotes.Where(s => s.LoteId == LoteId && s.Estado == EstadoArea.Activo),
    ];

    /// <summary>"Sin asignar" seguido de los usuarios activos.</summary>
    public IReadOnlyList<PersonaResponsable> Encargados { get; }

    /// <summary>Lote y sublote fijados por el flujo "Sublote guardado".</summary>
    public bool Bloqueado { get; }

    public string CostoTotal => "$ 0,00";

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Tipo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SublotesDisponibles))]
    public partial string? LoteId { get; set; }

    [ObservableProperty]
    public partial string SubloteId { get; set; }

    [ObservableProperty]
    public partial DateTime? FechaSiembra { get; set; }

    [ObservableProperty]
    public partial DateTime? FechaFinalizacion { get; set; }

    [ObservableProperty]
    public partial EstadoCultivo Estado { get; set; }

    [ObservableProperty]
    public partial string EncargadoId { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    /// <summary>Ruta de la imagen elegida (JPG o PNG), o null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneImagen))]
    public partial string? Imagen { get; set; }

    public bool TieneImagen => !string.IsNullOrEmpty(Imagen);

    [ObservableProperty]
    public partial string? ErrorNombre { get; private set; }

    [ObservableProperty]
    public partial string? ErrorLote { get; private set; }

    [ObservableProperty]
    public partial string? ErrorFechaSiembra { get; private set; }

    [ObservableProperty]
    public partial string? ErrorFechaFinalizacion { get; private set; }

    partial void OnNombreChanged(string value) => ErrorNombre = null;

    partial void OnLoteIdChanged(string? value)
    {
        ErrorLote = null;
        if (!Bloqueado)
        {
            // Cambiar de lote limpia el sublote, como en el prototipo.
            SubloteId = string.Empty;
        }
    }

    partial void OnFechaSiembraChanged(DateTime? value) => ErrorFechaSiembra = null;

    partial void OnFechaFinalizacionChanged(DateTime? value) => ErrorFechaFinalizacion = null;

    public bool Validar()
    {
        ErrorNombre = string.IsNullOrWhiteSpace(Nombre) ? "Ingresa el nombre del cultivo." : null;
        ErrorLote = LotesActivos.Any(l => l.Id == LoteId) ? null : "Selecciona un lote activo.";
        ErrorFechaSiembra = FechaSiembra is null ? "Selecciona la fecha de siembra." : null;
        ErrorFechaFinalizacion = FechaSiembra is { } siembra && FechaFinalizacion is { } fin && fin.Date < siembra.Date
            ? "La finalización no puede ser anterior a la siembra."
            : null;
        return ErrorNombre is null && ErrorLote is null && ErrorFechaSiembra is null && ErrorFechaFinalizacion is null;
    }

    public Cultivo CrearCultivo() => new(
        string.Empty,
        _unidad.Id,
        LoteId!,
        string.IsNullOrEmpty(SubloteId) ? null : SubloteId,
        Nombre.Trim(),
        Tipo,
        DateOnly.FromDateTime(FechaSiembra!.Value),
        FechaFinalizacion is { } fin ? DateOnly.FromDateTime(fin) : null,
        Estado,
        string.IsNullOrEmpty(EncargadoId) ? null : EncargadoId,
        Descripcion.Trim(),
        0m,
        Imagen);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (Validar())
        {
            await _alGuardar(CrearCultivo());
        }
    }

    [RelayCommand]
    private void QuitarImagen() => Imagen = null;

    [RelayCommand]
    private void Cancelar() => _alCancelar();
}
