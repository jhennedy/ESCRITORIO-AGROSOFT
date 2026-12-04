using System.Globalization;
using System.Windows.Data;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>Invierte un valor booleano.</summary>
[ValueConversion(typeof(bool), typeof(bool))]
public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
