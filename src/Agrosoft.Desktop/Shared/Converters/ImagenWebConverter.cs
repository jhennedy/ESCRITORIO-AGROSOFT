using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Convierte una URL https (por ejemplo la foto de una ficha de AgroVisión) en una imagen que WPF descarga en segundo
/// plano. El parámetro opcional es el ancho en píxeles al que se decodifica (miniaturas). Null si la URL no es válida.
/// </summary>
/// <remarks>No se congela la imagen: WPF no permite congelarla mientras se descarga.</remarks>
public sealed class ImagenWebConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string texto || !Uri.TryCreate(texto, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        try
        {
            var imagen = new BitmapImage();
            imagen.BeginInit();
            imagen.UriSource = uri;
            imagen.CacheOption = BitmapCacheOption.OnLoad;
            if (int.TryParse(parameter as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ancho) && ancho > 0)
            {
                imagen.DecodePixelWidth = ancho;
            }

            imagen.EndInit();
            return imagen;
        }
        catch (Exception ex) when (ex is System.IO.IOException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
