using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Shared.ViewModels;

/// <summary>
/// Base de las ventanas modales (overlay + tarjeta centrada del prototipo).
/// Se abren con <see cref="Services.IDialogService"/> y se muestran en el Shell, encima de toda la ventana.
/// </summary>
public abstract partial class DialogoViewModel : ViewModelBase
{
    /// <summary>Se dispara cuando el diálogo pide cerrarse (botón X, Cancelar o acción completada).</summary>
    public event EventHandler? CierreSolicitado;

    /// <summary>Ancho de la tarjeta, igual al del prototipo (por ejemplo 520 o 380).</summary>
    public virtual double Ancho => 520;

    /// <summary>Ocupa toda la ventana sin tarjeta ni márgenes (por ejemplo la vista previa del PDF de Reportes).</summary>
    public virtual bool PantallaCompleta => false;

    /// <summary>Se ejecuta al cerrar el diálogo por cualquier vía.</summary>
    public virtual void AlCerrar()
    {
    }

    [RelayCommand]
    public void Cerrar() => CierreSolicitado?.Invoke(this, EventArgs.Empty);
}
