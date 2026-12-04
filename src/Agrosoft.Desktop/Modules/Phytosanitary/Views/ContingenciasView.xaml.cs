using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Agrosoft.Desktop.Modules.Phytosanitary.ViewModels;

namespace Agrosoft.Desktop.Modules.Phytosanitary.Views;

public partial class ContingenciasView : UserControl
{
    public ContingenciasView() => InitializeComponent();

    /// <summary>Clic en la tarjeta: abre el detalle. Los botones de la tarjeta marcan el clic como atendido.</summary>
    private void AlPulsarTarjeta(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TarjetaContingencia tarjeta } && DataContext is ContingenciasViewModel vm)
        {
            vm.VerDetalleCommand.Execute(tarjeta);
        }
    }
}
