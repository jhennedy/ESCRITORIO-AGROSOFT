using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Aviso "Sublote guardado. ¿Quieres registrar un cultivo en este sublote?" (cropPrompt de DetalleUnidad.tsx).
/// Solo se ofrece cuando el sublote queda activo; "Crear cultivo" solo aparece si el rol puede crear.
/// </summary>
public sealed partial class SubloteGuardadoViewModel(bool puedeCrear, Action crearCultivo) : DialogoViewModel
{
    public override double Ancho => 420;

    public bool PuedeCrear { get; } = puedeCrear;

    [RelayCommand]
    private void CrearCultivo()
    {
        if (!PuedeCrear)
        {
            return;
        }

        Cerrar();
        crearCultivo();
    }
}
