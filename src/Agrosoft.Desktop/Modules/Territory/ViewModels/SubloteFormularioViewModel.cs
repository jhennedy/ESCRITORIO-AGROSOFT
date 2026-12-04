using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// "Registrar sublote" (SublotFormScreen de DetalleUnidad.tsx). Solo admite lotes activos; los puntos
/// iniciales son los del lote reducidos un 18 % hacia su centroide, y ningún punto puede quedar fuera del lote.
/// </summary>
public sealed partial class SubloteFormularioViewModel : ViewModelBase
{
    private readonly UnidadProductiva _unidad;
    private readonly Func<Sublote, Task> _alGuardar;
    private readonly Action _alCancelar;

    public SubloteFormularioViewModel(
        UnidadProductiva unidad,
        IReadOnlyList<Lote> lotes,
        string? loteInicialId,
        Func<Sublote, Task> alGuardar,
        Action alCancelar)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(lotes);
        _unidad = unidad;
        _alGuardar = alGuardar;
        _alCancelar = alCancelar;
        LotesActivos = lotes.Where(l => l.Estado == EstadoArea.Activo).ToList();
        Nombre = string.Empty;
        Descripcion = string.Empty;
        Editor = new EditorCoordenadasViewModel([]);
        Editor.Cambiado += (_, _) => ActualizarFuera();
        LoteId = LotesActivos.Any(l => l.Id == loteInicialId) ? loteInicialId : LotesActivos.FirstOrDefault()?.Id;
        if (LoteId is null)
        {
            OnLoteIdChanged(null);
        }
    }

    public string Titulo => "Registrar sublote";

    public string Subtitulo => $"Unidad productiva: {_unidad.Nombre}";

    public IReadOnlyList<Lote> LotesActivos { get; }

    public EditorCoordenadasViewModel Editor { get; }

    public Lote? Lote => LotesActivos.FirstOrDefault(l => l.Id == LoteId);

    public bool TieneLote => Lote is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Lote), nameof(TieneLote))]
    public partial string? LoteId { get; set; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial EstadoArea Estado { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [ObservableProperty]
    public partial string? ErrorLote { get; private set; }

    [ObservableProperty]
    public partial string? ErrorNombre { get; private set; }

    [ObservableProperty]
    public partial string? ErrorPoligono { get; private set; }

    /// <summary>"El punto P2 queda fuera del Lote 1. …" (se muestra mientras haya un punto fuera).</summary>
    [ObservableProperty]
    public partial string? ErrorFuera { get; private set; }

    partial void OnNombreChanged(string value) => ErrorNombre = null;

    partial void OnLoteIdChanged(string? value)
    {
        ErrorLote = null;
        var lote = Lote;
        var puntos = lote is null
            ? []
            : lote.Poligono.Take(4).Select(p => (
                EditorCoordenadasViewModel.Texto((p.Latitud * 0.82) + (lote.Centroide.Latitud * 0.18)),
                EditorCoordenadasViewModel.Texto((p.Longitud * 0.82) + (lote.Centroide.Longitud * 0.18)))).ToList();
        Editor.Reemplazar(puntos.Count >= 3 ? puntos : Enumerable.Repeat((string.Empty, string.Empty), 4));
    }

    public bool Validar()
    {
        ErrorLote = Lote is null ? "Selecciona un lote activo." : null;
        ErrorNombre = string.IsNullOrWhiteSpace(Nombre) ? "Ingresa el nombre del sublote." : null;
        ErrorPoligono = Editor.Medida.EsValido ? null : MensajesPoligono.Incompleto;
        ActualizarFuera();
        return ErrorLote is null && ErrorNombre is null && ErrorPoligono is null && ErrorFuera is null;
    }

    public Sublote CrearSublote() => new(
        string.Empty,
        Lote!.Id,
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
            await _alGuardar(CrearSublote());
        }
    }

    [RelayCommand]
    private void Cancelar() => _alCancelar();

    private void ActualizarFuera()
    {
        ErrorPoligono = null;
        var lote = Lote;
        var indice = lote is null ? -1 : CalculoPoligono.PuntoFueraDe(Editor.Coordenadas, lote.Poligono);
        ErrorFuera = indice < 0
            ? null
            : $"El punto P{indice + 1} queda fuera del {lote!.Nombre}. Ajusta su latitud o longitud para que el sublote quede dentro del lote.";
    }
}
