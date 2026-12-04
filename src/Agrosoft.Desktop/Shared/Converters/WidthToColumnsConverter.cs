using System.Globalization;
using System.Windows.Data;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Número de columnas según el ancho disponible, como las cuadrículas adaptables del prototipo.
/// ConverterParameter = "anchoMinimo:columnasEstrechas:columnasAnchas", por ejemplo "560:2:4".
/// </summary>
public sealed class WidthToColumnsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var partes = (parameter as string)?.Split(':');
        if (value is not double ancho || partes is not { Length: 3 }
            || !double.TryParse(partes[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var minimo)
            || !int.TryParse(partes[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var estrechas)
            || !int.TryParse(partes[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var anchas))
        {
            return 1;
        }

        return ancho > 0 && ancho < minimo ? estrechas : anchas;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
