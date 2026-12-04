using System.Globalization;
using System.Windows.Data;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// true cuando todos los valores enlazados son iguales. Marca la opción seleccionada de una lista
/// (por ejemplo la tarjeta del tipo de movimiento) comparando el valor de la opción con el del ViewModel.
/// </summary>
public sealed class IgualesConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is { Length: > 1 } && values.Skip(1).All(v => Equals(v, values[0]));

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Producto de los valores numéricos enlazados (ancho del contenedor × fracción, para barras de avance).</summary>
public sealed class ProductoConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Aggregate(1d, (producto, valor) => valor is double numero && !double.IsNaN(numero) ? producto * numero : 0d);

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
