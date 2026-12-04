using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Modules.Sales.Views;

public partial class FacturaView : UserControl
{
    public FacturaView() => InitializeComponent();

    /// <summary>Imprimir y Descargar abren el diálogo de impresión (window.print del prototipo; permite guardar como PDF).</summary>
    private void AlImprimir(object sender, RoutedEventArgs e)
    {
        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() == true)
        {
            dialogo.PrintVisual(Documento, "Factura AgroSoft");
        }
    }
}
