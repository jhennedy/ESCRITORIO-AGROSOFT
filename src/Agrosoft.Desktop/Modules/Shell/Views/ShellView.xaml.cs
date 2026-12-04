using System.Windows.Controls;

namespace Agrosoft.Desktop.Modules.Shell.Views;

/// <summary>
/// Estructura principal tras iniciar sesión (Layout.tsx): menú lateral, barra superior, contenido,
/// asistente virtual y diálogo de cierre de sesión. Sin lógica: todo está en ShellViewModel.
/// </summary>
public partial class ShellView : UserControl
{
    public ShellView()
    {
        InitializeComponent();
    }
}
