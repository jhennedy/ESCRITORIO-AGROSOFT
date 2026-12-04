using System.Globalization;
using System.Windows.Data;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Columnas de una cuadrícula "repeat(auto-fill, minmax(N px, 1fr))" del prototipo: cuántas tarjetas de ancho
/// mínimo N caben en el ancho disponible. ConverterParameter = "anchoMinimo:separacion", por ejemplo "310:18".
/// </summary>
public sealed class ColumnasAutoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var partes = (parameter as string)?.Split(':');
        if (value is not double ancho || ancho <= 0 || partes is not { Length: 2 }
            || !double.TryParse(partes[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var minimo)
            || !double.TryParse(partes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var separacion))
        {
            return 1;
        }

        // El contenedor ya incluye la separación de la última columna (margen negativo), por eso se suma una vez.
        return Calcular(ancho, minimo, separacion);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    public static int Calcular(double ancho, double minimo, double separacion) =>
        Math.Max(1, (int)Math.Floor(ancho / (minimo + separacion)));
}
