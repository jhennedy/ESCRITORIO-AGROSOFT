namespace Agrosoft.Desktop.Modules.Shell.Messages;

/// <summary>
/// Mensaje que envían el menú lateral o la barra superior para pedir confirmación de cierre de sesión.
/// Lo recibe el ShellViewModel, que muestra el diálogo "¿Cerrar sesión?".
/// </summary>
public sealed record CierreSesionSolicitadoMessage;
