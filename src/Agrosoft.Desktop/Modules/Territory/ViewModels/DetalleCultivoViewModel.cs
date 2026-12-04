using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Modal "Ver detalle" de un cultivo (selectedCrop en CropsTab de DetalleUnidad.tsx).
/// Si el cultivo está finalizado ofrece "Reabrir cultivo" (solo quien puede editar);
/// si no, "Trabajar con este cultivo", que lo deja como cultivo activo y abre Actividades.
/// </summary>
public sealed partial class DetalleCultivoViewModel : DialogoViewModel
{
    private readonly Func<TarjetaCultivo, Task> _reabrir;
    private readonly Func<TarjetaCultivo, Task> _trabajar;

    public DetalleCultivoViewModel(
        TarjetaCultivo cultivo,
        bool puedeEditar,
        Func<TarjetaCultivo, Task> reabrir,
        Func<TarjetaCultivo, Task> trabajar)
    {
        ArgumentNullException.ThrowIfNull(cultivo);
        PuedeEditar = puedeEditar;
        _reabrir = reabrir;
        _trabajar = trabajar;
        Cultivo = cultivo;
    }

    public override double Ancho => 480;

    public bool PuedeEditar { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarReabrir), nameof(MostrarTrabajar))]
    public partial TarjetaCultivo Cultivo { get; private set; }

    public bool MostrarReabrir => Cultivo.EstaFinalizado && PuedeEditar;

    public bool MostrarTrabajar => !Cultivo.EstaFinalizado;

    [RelayCommand]
    private async Task ReabrirAsync()
    {
        if (!MostrarReabrir)
        {
            return;
        }

        await _reabrir(Cultivo);
        // El modal sigue abierto mostrando el cultivo ya activo, como en el prototipo.
        Cultivo = Cultivo.Reabierto();
    }

    [RelayCommand]
    private async Task TrabajarAsync()
    {
        if (!MostrarTrabajar)
        {
            return;
        }

        Cerrar();
        await _trabajar(Cultivo);
    }
}
