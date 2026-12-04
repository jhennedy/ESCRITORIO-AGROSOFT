using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// "Registrar lote" / "Editar lote" (LotFormScreen de DetalleUnidad.tsx): datos del lote, coordenadas del
/// polígono y mapa con área y centroide calculados.
/// </summary>
public sealed partial class LoteFormularioViewModel : ViewModelBase
{
    /// <summary>Rectángulo de ejemplo con que empieza un lote nuevo (initialPoints del prototipo).</summary>
    private static readonly PuntoGeografico[] PuntosIniciales =
    [
        new(2.9300, -75.2800), new(2.9300, -75.2791), new(2.9306, -75.2791), new(2.9306, -75.2800),
    ];

    private readonly UnidadProductiva _unidad;
    private readonly Lote? _original;
    private readonly Func<Lote, Task> _alGuardar;
    private readonly Action _alCancelar;

    public LoteFormularioViewModel(UnidadProductiva unidad, Lote? original, Func<Lote, Task> alGuardar, Action alCancelar)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        _unidad = unidad;
        _original = original;
        _alGuardar = alGuardar;
        _alCancelar = alCancelar;
        Nombre = original?.Nombre ?? string.Empty;
        Estado = original?.Estado ?? EstadoArea.Activo;
        Descripcion = original?.Descripcion ?? string.Empty;
        Editor = new EditorCoordenadasViewModel(original?.Poligono ?? PuntosIniciales);
        Editor.Cambiado += (_, _) => ErrorPoligono = null;
    }

    public string Titulo => _original is null ? "Registrar lote" : "Editar lote";

    public string Subtitulo => $"Unidad productiva: {_unidad.Nombre}";

    public string UnidadNombre => _unidad.Nombre;

    public EditorCoordenadasViewModel Editor { get; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial EstadoArea Estado { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [ObservableProperty]
    public partial string? ErrorNombre { get; private set; }

    [ObservableProperty]
    public partial string? ErrorPoligono { get; private set; }

    partial void OnNombreChanged(string value) => ErrorNombre = null;

    public bool Validar()
    {
        ErrorNombre = string.IsNullOrWhiteSpace(Nombre) ? "Ingresa el nombre del lote." : null;
        ErrorPoligono = Editor.Medida.EsValido ? null : MensajesPoligono.Incompleto;
        return ErrorNombre is null && ErrorPoligono is null;
    }

    public Lote CrearLote() => new(
        _original?.Id ?? string.Empty,
        _unidad.Id,
        Nombre.Trim(),
        Estado,
        Descripcion.Trim(),
        Editor.Coordenadas,
        Editor.Medida.AreaM2,
        Editor.Medida.Centroide);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (Validar())
        {
            await _alGuardar(CrearLote());
        }
    }

    [RelayCommand]
    private void Cancelar() => _alCancelar();
}

/// <summary>Mensajes de validación del polígono y opciones comunes de lote y sublote.</summary>
public static class MensajesPoligono
{
    public const string Incompleto = "Completa la latitud y la longitud de al menos 3 puntos (grados decimales distintos de 0).";

    /// <summary>Opciones del selector "Estado *" de lote y sublote.</summary>
    public static IReadOnlyList<KeyValuePair<EstadoArea, string>> EstadosArea { get; } =
        [KeyValuePair.Create(EstadoArea.Activo, "Activo"), KeyValuePair.Create(EstadoArea.Inactivo, "Inactivo")];
}
