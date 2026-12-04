using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>Convierte un color hexadecimal (#RRGGBB) de los modelos de gráficas en un pincel.</summary>
public sealed class HexToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string hex || ColorConverter.ConvertFromString(hex) is not Color color)
        {
            return Brushes.Transparent;
        }

        var brocha = new SolidColorBrush(color);
        brocha.Freeze();
        return brocha;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
