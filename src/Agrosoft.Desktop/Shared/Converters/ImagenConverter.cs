using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Convierte la ruta de un archivo o una data URL ("data:image/png;base64,…", como la guarda la API) en una imagen.
/// Devuelve null si el texto no es una imagen válida, para que se vean las iniciales en su lugar.
/// </summary>
public sealed class ImagenConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string texto ? Cargar(texto) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    public static BitmapImage? Cargar(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        try
        {
            var imagen = new BitmapImage();
            imagen.BeginInit();
            imagen.CacheOption = BitmapCacheOption.OnLoad;
            if (texto.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var coma = texto.IndexOf(',', StringComparison.Ordinal);
                imagen.StreamSource = new MemoryStream(System.Convert.FromBase64String(texto[(coma + 1)..]));
            }
            else
            {
                imagen.UriSource = new Uri(texto, UriKind.Absolute);
            }

            imagen.EndInit();
            imagen.Freeze();
            return imagen;
        }
        catch (Exception ex) when (ex is FormatException or IOException or UriFormatException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }
}
