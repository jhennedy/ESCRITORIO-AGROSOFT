using System.Globalization;
using System.Windows.Data;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Pestañas y controles segmentados: true cuando el valor coincide con ConverterParameter (texto del enum).
/// Al marcarse devuelve ese valor al ViewModel.
/// </summary>
public sealed class EnumBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is not null && string.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null)
        {
            return Binding.DoNothing;
        }

        var tipo = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return tipo.IsEnum ? Enum.Parse(tipo, parameter.ToString()!) : parameter.ToString()!;
    }
}

/// <summary>Multiplica un número por ConverterParameter (por ejemplo, alto máximo de un modal = 90 % de la ventana).</summary>
public sealed class MultiplicarConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double numero && double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var factor)
            ? numero * factor
            : value ?? 0d;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
