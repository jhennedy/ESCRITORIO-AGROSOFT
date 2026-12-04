using System.Globalization;
using System.Windows.Data;
using System.Windows;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Valor nulo, texto vacío o cero → Collapsed; cualquier otro → Visible.
/// Con ConverterParameter="Invert" invierte el resultado.
/// </summary>
public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var tieneValor = value switch
        {
            null => false,
            string texto => !string.IsNullOrWhiteSpace(texto),
            int numero => numero != 0,
            _ => true,
        };

        if (BoolToVisibilityConverter.EsInvertido(parameter))
        {
            tieneValor = !tieneValor;
        }

        return tieneValor ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
