using System.Windows.Controls;
using System.Windows.Input;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;

namespace Agrosoft.Desktop.Modules.Inventory.Views;

/// <summary>Inventario.</summary>
public partial class InventarioView : UserControl
{
    public InventarioView() => InitializeComponent();

    /// <summary>Clic en una fila de la tabla: abre el detalle (los botones de la fila marcan el evento como atendido).</summary>
    private void AlPulsarFila(object sender, MouseButtonEventArgs e)
    {
        if (sender is DataGridRow { Item: FilaItem fila } && DataContext is InventarioViewModel vm)
        {
            vm.VerDetalleCommand.Execute(fila);
        }
    }
}
