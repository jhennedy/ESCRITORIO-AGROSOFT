using Agrosoft.Core.Territory;

namespace Agrosoft.Core.Tests.Territory;

/// <summary>calculatePolygon y findOutsidePoint de DetalleUnidad.tsx.</summary>
public class CalculoPoligonoTests
{
    private static readonly PuntoGeografico[] Lote1 =
        [new(2.9300, -75.2800), new(2.9300, -75.2791), new(2.9306, -75.2791), new(2.9306, -75.2800)];

    [Fact]
    public void Calcular_AreaYCentroideDeUnRectangulo()
    {
        var medida = CalculoPoligono.Calcular(Lote1);

        // 0,0006° de latitud × 0,0009° de longitud a 2,93° N ≈ 66,8 m × 100,1 m ≈ 6.690 m².
        Assert.True(medida.EsValido);
        Assert.InRange(medida.AreaM2, 6600, 6750);
        Assert.Equal(2.9303, medida.Centroide.Latitud, 6);
        Assert.Equal(-75.27955, medida.Centroide.Longitud, 6);
    }

    [Fact]
    public void Calcular_MenosDeTresPuntos_NoEsValido() =>
        Assert.False(CalculoPoligono.Calcular([new(2.93, -75.28), new(2.93, -75.27)]).EsValido);

    [Fact]
    public void PuntoFueraDe_DevuelveElIndiceDelPrimerPuntoFuera()
    {
        PuntoGeografico[] dentro = [new(2.9301, -75.2799), new(2.9301, -75.2792), new(2.9305, -75.2795)];
        PuntoGeografico[] fuera = [new(2.9301, -75.2799), new(2.9320, -75.2792), new(2.9305, -75.2795)];

        Assert.Equal(-1, CalculoPoligono.PuntoFueraDe(dentro, Lote1));
        Assert.Equal(1, CalculoPoligono.PuntoFueraDe(fuera, Lote1));
    }
}
