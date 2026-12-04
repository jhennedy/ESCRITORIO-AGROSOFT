using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using QRCoder;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>Convierte un texto (por ejemplo la URL pública de una factura) en la imagen de su código QR (nivel M).</summary>
public sealed class QrConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(datos).GetGraphic(10, drawQuietZones: true);
        var imagen = new BitmapImage();
        using (var flujo = new MemoryStream(png))
        {
            imagen.BeginInit();
            imagen.CacheOption = BitmapCacheOption.OnLoad;
            imagen.StreamSource = flujo;
            imagen.EndInit();
        }

        imagen.Freeze();
        return imagen;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
