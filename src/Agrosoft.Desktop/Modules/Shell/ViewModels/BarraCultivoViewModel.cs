using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>
/// Barra "Unidad · Lote · Sublote · Cultivo" con el botón "Cambiar cultivo" (Layout.tsx).
/// Solo se muestra con un cultivo activo y en las páginas de CONTEXT_PAGES (activeContext.ts).
/// </summary>
public sealed partial class BarraCultivoViewModel : ViewModelBase, IDisposable
{
    /// <summary>Páginas que muestran la barra de contexto del cultivo (CONTEXT_PAGES).</summary>
    public static IReadOnlySet<PageKey> PaginasConContexto { get; } = new HashSet<PageKey>
    {
        PageKey.Actividades, PageKey.Incidencias, PageKey.Tratamientos, PageKey.Sensores,
        PageKey.Cosechas, PageKey.Ventas, PageKey.NuevaVenta, PageKey.DetalleVenta, PageKey.Factura,
    };

    private readonly INavigationService _navegacion;
    private readonly IContextoCultivo _contexto;

    public BarraCultivoViewModel(INavigationService navegacion, IContextoCultivo contexto)
    {
        _navegacion = navegacion;
        _contexto = contexto;
        _navegacion.Navegado += AlCambiar;
        _contexto.Cambiado += AlCambiar;
        Actualizar();
    }

    [ObservableProperty]
    public partial bool EsVisible { get; private set; }

    /// <summary>"Unidad: Pancoger · Lote: Lote 1 · Sublote: Sublote 1A · Cultivo: Fríjol".</summary>
    [ObservableProperty]
    public partial string Texto { get; private set; } = string.Empty;

    /// <summary>Quita el cultivo activo y vuelve a Unidades productivas.</summary>
    [RelayCommand]
    private void CambiarCultivo()
    {
        _contexto.Limpiar();
        _navegacion.NavegarA(PageKey.Unidades);
    }

    public void Dispose()
    {
        _navegacion.Navegado -= AlCambiar;
        _contexto.Cambiado -= AlCambiar;
    }

    private void AlCambiar(object? sender, EventArgs e) => Actualizar();

    private void Actualizar()
    {
        var cultivo = _contexto.Actual;
        EsVisible = cultivo is not null
            && _navegacion.PaginaActual is { } pagina
            && PaginasConContexto.Contains(pagina);
        Texto = cultivo is null
            ? string.Empty
            : $"Unidad: {cultivo.UnidadNombre} · Lote: {cultivo.LoteNombre} · Sublote: {cultivo.SubloteNombre ?? "Sin sublote"} · Cultivo: {cultivo.CultivoNombre}";
    }
}
