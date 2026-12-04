using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Agrosoft.Desktop.Modules.Sales.ViewModels;

namespace Agrosoft.Desktop.Modules.Sales.Views;

public partial class VentasView : UserControl
{
    public VentasView()
    {
        InitializeComponent();
        DataContextChanged += AlCambiarDataContext;
    }

    /// <summary>Clic en una fila: abre el detalle de la venta.</summary>
    private void AlPulsarFila(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FilaVenta fila } && DataContext is VentasViewModel vm)
        {
            vm.AbrirCommand.Execute(fila);
        }
    }

    /// <summary>"Nuevo cliente" lleva el foco al nombre del formulario (scrollIntoView del prototipo).</summary>
    private void AlCambiarDataContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyPropertyChanged anterior)
        {
            anterior.PropertyChanged -= AlCambiarPropiedad;
        }

        if (e.NewValue is INotifyPropertyChanged nuevo)
        {
            nuevo.PropertyChanged += AlCambiarPropiedad;
        }
    }

    private void AlCambiarPropiedad(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VentasViewModel.SolicitudNuevoCliente))
        {
            TarjetaCliente.BringIntoView();
            Dispatcher.BeginInvoke(() => NombreCliente.Focus());
        }
    }
}
