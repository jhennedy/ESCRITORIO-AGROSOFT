using Agrosoft.Desktop.Modules.Shell;

namespace Agrosoft.Desktop.Tests.Modules.Shell;

/// <summary>La ventana nunca debe superar el área visible del monitor (diagnóstico de scroll, causa 1).</summary>
public class DimensionesVentanaTests
{
    [Fact]
    public void MonitorGrande_UsaElTamanoDelPrototipo()
    {
        var (ancho, alto, anchoMinimo, altoMinimo) = DimensionesVentana.Calcular(1536, 912);

        Assert.Equal(1366, ancho);
        Assert.Equal(820, alto);
        Assert.Equal(1000, anchoMinimo);
        Assert.Equal(600, altoMinimo);
    }

    [Theory]
    [InlineData(1366, 728)]   // portátil 1366 × 768 con barra de tareas
    [InlineData(1093, 590)]   // 1366 × 768 con escalado del 125 %
    [InlineData(800, 500)]    // pantalla muy pequeña
    public void MonitorPequeno_LaVentanaCabeEnElAreaDeTrabajo(double anchoTrabajo, double altoTrabajo)
    {
        var (ancho, alto, anchoMinimo, altoMinimo) = DimensionesVentana.Calcular(anchoTrabajo, altoTrabajo);

        Assert.True(ancho <= anchoTrabajo && alto <= altoTrabajo);
        Assert.True(anchoMinimo <= ancho && altoMinimo <= alto);
    }
}
