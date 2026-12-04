using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Agrosoft.Desktop.Modules.Reports.Views;

/// <summary>Plantillas de Reportes. "Imprimir" envía la hoja del PDF a la impresora (window.print del prototipo).</summary>
public partial class ReportesPlantillas : ResourceDictionary
{
    public ReportesPlantillas() => InitializeComponent();

    private void AlImprimir(object sender, RoutedEventArgs e)
    {
        if (sender is not DependencyObject origen || BuscarHoja(Window.GetWindow(origen)) is not { } hoja)
        {
            return;
        }

        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() == true)
        {
            dialogo.PrintVisual(hoja, "Reporte AgroSoft");
        }
    }

    /// <summary>La hoja A4 (Border de 794 px) de la vista previa abierta.</summary>
    private static Border? BuscarHoja(DependencyObject? raiz)
    {
        if (raiz is null)
        {
            return null;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var hijo = VisualTreeHelper.GetChild(raiz, i);
            if (hijo is Border { Name: "Hoja" } hoja)
            {
                return hoja;
            }

            if (BuscarHoja(hijo) is { } encontrada)
            {
                return encontrada;
            }
        }

        return null;
    }
}
