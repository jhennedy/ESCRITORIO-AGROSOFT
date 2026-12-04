using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>Crea el ViewModel de una página aplicando los permisos del usuario actual.</summary>
public interface IPageFactory
{
    PageViewModel Crear(PageKey pagina, object? parametro = null);
}
