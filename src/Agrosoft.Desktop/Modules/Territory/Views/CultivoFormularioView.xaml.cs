using System.IO;
using System.Windows;
using System.Windows.Controls;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Microsoft.Win32;

namespace Agrosoft.Desktop.Modules.Territory.Views;

/// <summary>"Agregar cultivo". Elegir o soltar la imagen es interacción de la vista (input type="file" del prototipo).</summary>
public partial class CultivoFormularioView : UserControl
{
    public CultivoFormularioView() => InitializeComponent();

    private CultivoFormularioViewModel? Vm => DataContext as CultivoFormularioViewModel;

    private void AlElegirImagen(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog { Filter = "Imágenes JPG o PNG|*.jpg;*.jpeg;*.png", Title = "Imagen del cultivo" };
        if (dialogo.ShowDialog(Window.GetWindow(this)) == true && Vm is { } vm)
        {
            vm.Imagen = dialogo.FileName;
        }
    }

    private void AlSoltarImagen(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } archivos && Vm is { } vm)
        {
            var extension = Path.GetExtension(archivos[0]).ToUpperInvariant();
            if (extension is ".JPG" or ".JPEG" or ".PNG")
            {
                vm.Imagen = archivos[0];
            }
        }
    }
}
