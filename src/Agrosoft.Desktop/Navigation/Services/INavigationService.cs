using System.ComponentModel;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>Navegación entre módulos dentro del Shell, con historial para el botón "Volver".</summary>
public interface INavigationService : INotifyPropertyChanged
{
    PageKey? PaginaActual { get; }

    PageViewModel? VistaActual { get; }

    bool PuedeVolver { get; }

    /// <summary>Se dispara después de cada cambio de página.</summary>
    event EventHandler? Navegado;

    /// <summary>
    /// Abre una página. El parámetro opcional identifica el registro que se muestra
    /// (por ejemplo, la unidad productiva en "Detalle de unidad"), igual que navigate(page, params) del prototipo.
    /// </summary>
    void NavegarA(PageKey pagina, object? parametro = null);

    void Volver();

    /// <summary>Limpia la página actual y el historial (al iniciar o cerrar sesión).</summary>
    void Reiniciar();
}
