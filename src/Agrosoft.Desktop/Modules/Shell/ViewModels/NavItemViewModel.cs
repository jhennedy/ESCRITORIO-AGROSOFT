using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>Opción del menú lateral.</summary>
public sealed partial class NavItemViewModel(NavEntryDefinition definicion) : ViewModelBase
{
    public string Clave => definicion.Clave;

    public string Etiqueta => definicion.Etiqueta;

    public string IconoKey => definicion.IconoKey;

    public PageKey Pagina => definicion.Pagina;

    [ObservableProperty]
    public partial bool EstaActivo { get; set; }
}
