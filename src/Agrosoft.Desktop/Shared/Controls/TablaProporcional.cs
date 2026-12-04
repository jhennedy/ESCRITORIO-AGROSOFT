using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Reparte el ancho de una tabla como una <c>&lt;table style="width:100%"&gt;</c> del prototipo: cada columna mide al
/// menos lo que ocupa su contenido y el ancho sobrante se reparte en proporción a ese contenido.
/// Uso: <c>&lt;DataGrid ctl:TablaProporcional.Activa="True" /&gt;</c>.
/// </summary>
/// <remarks>
/// Se recalcula al cargar la tabla y cada vez que cambian sus filas. Las columnas con ancho fijo en píxeles no se tocan.
/// Cada columna queda con <c>Width = contenido*</c> y <c>MinWidth = contenido</c>: nunca se recorta, y si no cabe, la
/// tabla se desplaza como antes.
/// </remarks>
public static class TablaProporcional
{
    public static readonly DependencyProperty ActivaProperty = DependencyProperty.RegisterAttached(
        "Activa", typeof(bool), typeof(TablaProporcional), new PropertyMetadata(false, AlCambiarActiva));

    public static bool GetActiva(DependencyObject d) => (bool)d.GetValue(ActivaProperty);
    public static void SetActiva(DependencyObject d, bool valor) => d.SetValue(ActivaProperty, valor);

    /// <summary>Columnas que administra esta tabla (las que no tenían ancho fijo), con su ancho mínimo original.</summary>
    private static readonly DependencyProperty ColumnasProperty = DependencyProperty.RegisterAttached(
        "Columnas", typeof(Dictionary<DataGridColumn, double>), typeof(TablaProporcional));

    private static readonly DependencyProperty PendienteProperty = DependencyProperty.RegisterAttached(
        "Pendiente", typeof(bool), typeof(TablaProporcional));

    private static void AlCambiarActiva(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid tabla || e.NewValue is not true) return;
        tabla.Loaded += (_, _) => Programar(tabla);
        ((INotifyCollectionChanged)tabla.Items).CollectionChanged += (_, _) => Programar(tabla);
    }

    private static void Programar(DataGrid tabla)
    {
        if ((bool)tabla.GetValue(PendienteProperty)) return;
        tabla.SetValue(PendienteProperty, true);
        tabla.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            tabla.SetValue(PendienteProperty, false);
            Repartir(tabla);
        });
    }

    private static void Repartir(DataGrid tabla)
    {
        if (!tabla.IsLoaded) return;
        if (tabla.GetValue(ColumnasProperty) is not Dictionary<DataGridColumn, double> columnas)
        {
            columnas = tabla.Columns.Where(c => !c.Width.IsAbsolute).ToDictionary(c => c, c => c.MinWidth);
            tabla.SetValue(ColumnasProperty, columnas);
        }

        var visibles = columnas.Keys.Where(c => c.Visibility == Visibility.Visible).ToList();
        foreach (var columna in visibles)
        {
            columna.MinWidth = columnas[columna];
            columna.Width = DataGridLength.Auto;
        }
        tabla.UpdateLayout();
        foreach (var columna in visibles)
        {
            var contenido = Math.Max(columna.ActualWidth, columnas[columna]);
            if (contenido <= 0) continue;
            columna.MinWidth = contenido;
            columna.Width = new DataGridLength(contenido, DataGridLengthUnitType.Star);
        }
    }
}
