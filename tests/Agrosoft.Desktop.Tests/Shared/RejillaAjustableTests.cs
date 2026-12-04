using Agrosoft.Desktop.Shared.Controls;

namespace Agrosoft.Desktop.Tests.Shared;

/// <summary>Columnas de la rejilla equivalente a <c>repeat(auto-fit, minmax(175px, 1fr))</c> con <c>gap: 11px</c>.</summary>
public class RejillaAjustableTests
{
    [Theory]
    [InlineData(1500, 4, 4)] // caben 8: auto-fit deja solo las 4 de los elementos, que se reparten el ancho
    [InlineData(1500, 3, 3)] // sin la tarjeta de utilidad (no administrador)
    [InlineData(560, 4, 3)]  // (560 + 11) / (175 + 11) = 3,07
    [InlineData(361, 4, 2)]  // justo dos columnas de 175 y una separación de 11
    [InlineData(360, 4, 1)]
    [InlineData(100, 4, 1)]  // nunca menos de una columna
    public void Calcula_las_columnas_como_auto_fit(double ancho, int elementos, int esperadas) =>
        Assert.Equal(esperadas, RejillaAjustable.Columnas(ancho, elementos, 175, 11));

    [Fact]
    public void Sin_ancho_limitado_pone_todos_en_una_fila() =>
        Assert.Equal(4, RejillaAjustable.Columnas(double.PositiveInfinity, 4, 175, 11));

    [Fact]
    public void Sin_elementos_usa_una_columna() =>
        Assert.Equal(1, RejillaAjustable.Columnas(800, 0, 175, 11));
}
