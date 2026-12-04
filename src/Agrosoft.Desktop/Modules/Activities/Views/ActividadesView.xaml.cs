using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Agrosoft.Desktop.Modules.Activities.ViewModels;

namespace Agrosoft.Desktop.Modules.Activities.Views;

public partial class ActividadesView : UserControl
{
    public ActividadesView() => InitializeComponent();

    /// <summary>Clic en una fila: abre el detalle de la actividad.</summary>
    private void AlPulsarFila(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FilaActividad fila } && DataContext is ActividadesViewModel vm)
        {
            vm.AbrirCommand.Execute(fila);
        }
    }
}
