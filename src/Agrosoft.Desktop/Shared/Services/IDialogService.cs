using System.ComponentModel;
using Agrosoft.Desktop.Shared.ViewModels;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>Ventanas modales mostradas por el Shell sobre toda la ventana.</summary>
public interface IDialogService : INotifyPropertyChanged
{
    /// <summary>Diálogo visible, o null.</summary>
    DialogoViewModel? Actual { get; }

    void Abrir(DialogoViewModel dialogo);

    void Cerrar();

    /// <summary>Muestra una confirmación y devuelve true si el usuario la acepta.</summary>
    Task<bool> ConfirmarAsync(string titulo, string mensaje, string textoConfirmar = "Eliminar", bool esPeligro = true, string iconoKey = "TriangleAlert");
}
