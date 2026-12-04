using System.Globalization;
using System.Windows.Data;
using System.Windows;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>true → Visible, false → Collapsed. Con ConverterParameter="Invert" invierte el resultado.</summary>
[ValueConversion(typeof(bool), typeof(Visibility))]
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is true;
        if (EsInvertido(parameter))
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is Visibility.Visible;
        return EsInvertido(parameter) ? !visible : visible;
    }

    internal static bool EsInvertido(object? parameter) =>
        string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase);
}
