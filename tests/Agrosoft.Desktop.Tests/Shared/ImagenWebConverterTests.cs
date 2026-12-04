using System.Globalization;
using Agrosoft.Desktop.Shared.Converters;

namespace Agrosoft.Desktop.Tests.Shared;

/// <summary>Fotos de internet (fichas de AgroVisión): solo https; lo demás no se carga.</summary>
public class ImagenWebConverterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no es una url")]
    [InlineData("http://agrovision.sbs/archivos/plagas/x.jpg")]
    [InlineData("file:///C:/Windows/win.ini")]
    public void Sin_url_https_no_hay_imagen(string? url) =>
        Assert.Null(new ImagenWebConverter().Convert(url, typeof(object), "96", CultureInfo.InvariantCulture));
}
