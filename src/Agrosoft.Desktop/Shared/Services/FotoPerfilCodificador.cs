using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>
/// Prepara la foto de perfil para la API: la reduce a 512 px como máximo y la guarda en JPEG como data URL.
/// Así una foto de hasta 2 MB (límite del prototipo) siempre cabe en el máximo de ~1 MB que acepta el servidor.
/// </summary>
public static class FotoPerfilCodificador
{
    public const int LadoMaximo = 512;

    /// <summary>Devuelve "data:image/jpeg;base64,…" con la imagen del archivo.</summary>
    public static string ADataUrl(string ruta)
    {
        var decodificador = BitmapDecoder.Create(new Uri(ruta, UriKind.Absolute), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource imagen = decodificador.Frames[0];
        var escala = Math.Min(1.0, (double)LadoMaximo / Math.Max(imagen.PixelWidth, imagen.PixelHeight));
        if (escala < 1.0)
        {
            imagen = new TransformedBitmap(imagen, new ScaleTransform(escala, escala));
        }

        // JPEG no admite transparencia: se pinta sobre blanco para que un PNG transparente no quede negro.
        var fondo = new DrawingVisual();
        using (var dibujo = fondo.RenderOpen())
        {
            var area = new System.Windows.Rect(0, 0, imagen.PixelWidth, imagen.PixelHeight);
            dibujo.DrawRectangle(Brushes.White, null, area);
            dibujo.DrawImage(imagen, area);
        }

        var lienzo = new RenderTargetBitmap(imagen.PixelWidth, imagen.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        lienzo.Render(fondo);

        var codificador = new JpegBitmapEncoder { QualityLevel = 88 };
        codificador.Frames.Add(BitmapFrame.Create(lienzo));
        using var flujo = new MemoryStream();
        codificador.Save(flujo);
        return $"data:image/jpeg;base64,{Convert.ToBase64String(flujo.ToArray())}";
    }
}
