using System.Windows.Controls;

namespace Agrosoft.Desktop.Modules.Inventory.Views;

public partial class CatalogosInventarioView : UserControl
{
    public CatalogosInventarioView() => InitializeComponent();

    /// <summary>Muestra solo las columnas del catálogo: Tipo (categorías), Ubicación (almacenes) y Descripción.</summary>
    private void AlCargarTabla(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not DataGrid { DataContext: ViewModels.CatalogoViewModel catalogo } tabla)
        {
            return;
        }

        tabla.Columns[1].Visibility = catalogo.EsCategoria ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        tabla.Columns[2].Visibility = catalogo.EsAlmacen ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        tabla.Columns[3].Visibility = catalogo.TieneDescripcion ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }
}
