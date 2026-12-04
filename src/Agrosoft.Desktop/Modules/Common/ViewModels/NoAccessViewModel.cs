using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;

namespace Agrosoft.Desktop.Modules.Common.ViewModels;

/// <summary>
/// Página que se muestra cuando el rol del usuario no tiene permiso para ver el módulo (NoAccess del prototipo).
/// La barra superior sigue mostrando el nombre del módulo, igual que en el prototipo.
/// </summary>
public sealed class NoAccessViewModel(PageDefinition definicion) : PageViewModel(definicion)
{
    public string Encabezado => "Sin acceso";

    public string Mensaje => "Tu rol no tiene permisos para entrar a esta pantalla.";
}
