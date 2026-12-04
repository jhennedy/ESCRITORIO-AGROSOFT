using System.Windows;
using Agrosoft.Desktop.Modules.Shell.ViewModels;

namespace Agrosoft.Desktop.Modules.Shell.Views;

/// <summary>
/// Ventana principal. Toda la lógica vive en <see cref="MainViewModel"/>; aquí solo se ajusta el tamaño
/// al área de trabajo del monitor para que el contenido siempre sea alcanzable con el desplazamiento.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        var area = SystemParameters.WorkArea;
        var (ancho, alto, anchoMinimo, altoMinimo) = DimensionesVentana.Calcular(area.Width, area.Height);
        Width = ancho;
        Height = alto;
        MinWidth = anchoMinimo;
        MinHeight = altoMinimo;
    }
}
