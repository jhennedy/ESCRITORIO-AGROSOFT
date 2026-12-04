using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;

namespace Agrosoft.Desktop.Modules.Common.ViewModels;

/// <summary>
/// Página de un módulo del prototipo que todavía no está implementado en el escritorio.
/// Se usa para todos los roles; el acceso ya fue validado por PageFactory.
/// </summary>
public sealed class ModuloPendienteViewModel(PageDefinition definicion) : PageViewModel(definicion)
{
    public string Descripcion => Definicion.Descripcion;
}
