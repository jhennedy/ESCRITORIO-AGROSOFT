using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Reenvía la rueda del mouse al contenedor padre cuando el control interno (tabla, lista, área de texto
/// o contenedor de desplazamiento horizontal) ya no puede desplazarse verticalmente.
/// </summary>
/// <remarks>
/// Sin esto, un ScrollViewer interno marca el evento como atendido aunque no se mueva, y la página
/// deja de desplazarse mientras el puntero está sobre una tabla (causa 3 del diagnóstico de scroll).
/// </remarks>
public static class ScrollAssist
{
    public static readonly DependencyProperty ReenviarRuedaProperty = DependencyProperty.RegisterAttached(
        "ReenviarRueda", typeof(bool), typeof(ScrollAssist), new PropertyMetadata(false, AlCambiar));

    /// <summary>
    /// Lleva el ScrollViewer al inicio cada vez que cambia el valor enlazado (por ejemplo, la página actual),
    /// igual que window.scrollTo(0, 0) al navegar en el prototipo.
    /// </summary>
    public static readonly DependencyProperty IrArribaConProperty = DependencyProperty.RegisterAttached(
        "IrArribaCon", typeof(object), typeof(ScrollAssist), new PropertyMetadata(null, AlCambiarContenido));

    public static object? GetIrArribaCon(DependencyObject element) => element.GetValue(IrArribaConProperty);

    public static void SetIrArribaCon(DependencyObject element, object? value) => element.SetValue(IrArribaConProperty, value);

    private static void AlCambiarContenido(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ScrollViewer visor)
        {
            visor.ScrollToHome();
            return;
        }

        // Puesto en el contenido de una página (por ejemplo, al abrir un formulario en lugar del detalle):
        // sube el contenedor desplazable más cercano, como window.scrollTo(0, 0) del prototipo.
        for (var padre = VisualTreeHelper.GetParent(d); padre is not null; padre = VisualTreeHelper.GetParent(padre))
        {
            if (padre is ScrollViewer contenedor)
            {
                contenedor.ScrollToHome();
                return;
            }
        }
    }

    public static bool GetReenviarRueda(DependencyObject element) => (bool)element.GetValue(ReenviarRuedaProperty);

    public static void SetReenviarRueda(DependencyObject element, bool value) => element.SetValue(ReenviarRuedaProperty, value);

    private static void AlCambiar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement elemento)
        {
            return;
        }

        elemento.PreviewMouseWheel -= AlGirarRueda;
        if ((bool)e.NewValue)
        {
            elemento.PreviewMouseWheel += AlGirarRueda;
        }
    }

    private static void AlGirarRueda(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not DependencyObject origen)
        {
            return;
        }

        var visor = origen as ScrollViewer ?? BuscarHijo<ScrollViewer>(origen);
        var puedeDesplazarse = visor is not null && visor.ScrollableHeight > 0
            && ((e.Delta > 0 && visor.VerticalOffset > 0) || (e.Delta < 0 && visor.VerticalOffset < visor.ScrollableHeight));
        if (puedeDesplazarse)
        {
            return;
        }

        e.Handled = true;
        if (VisualTreeHelper.GetParent(origen) is UIElement padre)
        {
            padre.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender,
            });
        }
    }

    private static T? BuscarHijo<T>(DependencyObject padre)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(padre); i++)
        {
            var hijo = VisualTreeHelper.GetChild(padre, i);
            if (hijo is T encontrado)
            {
                return encontrado;
            }

            if (BuscarHijo<T>(hijo) is { } profundo)
            {
                return profundo;
            }
        }

        return null;
    }
}
