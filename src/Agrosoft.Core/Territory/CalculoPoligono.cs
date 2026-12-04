namespace Agrosoft.Core.Territory;

/// <summary>Resultado del cálculo de un polígono: área en m² y centroide.</summary>
public sealed record MedidaPoligono(bool EsValido, double AreaM2, PuntoGeografico Centroide)
{
    public double AreaHa => AreaM2 / 10000;
}

/// <summary>
/// Cálculo de área y centroide de un polígono pequeño en grados decimales (calculatePolygon de DetalleUnidad.tsx):
/// proyección equirectangular local y fórmula del área de Gauss.
/// </summary>
public static class CalculoPoligono
{
    private const double MetrosPorGrado = 111320;

    public static MedidaPoligono Calcular(IReadOnlyList<PuntoGeografico> puntos)
    {
        ArgumentNullException.ThrowIfNull(puntos);
        var valido = puntos.Count >= 3 && puntos.All(p =>
            double.IsFinite(p.Latitud) && double.IsFinite(p.Longitud) && p.Latitud != 0 && p.Longitud != 0);
        if (!valido)
        {
            return new MedidaPoligono(false, 0, new PuntoGeografico(0, 0));
        }

        var escalaLat = MetrosPorGrado;
        var escalaLng = MetrosPorGrado * Math.Cos(puntos[0].Latitud * Math.PI / 180);
        var suma = 0d;
        for (var i = 0; i < puntos.Count; i++)
        {
            var a = puntos[i];
            var b = puntos[(i + 1) % puntos.Count];
            suma += (a.Longitud * escalaLng * (b.Latitud * escalaLat)) - (b.Longitud * escalaLng * (a.Latitud * escalaLat));
        }

        var centroide = new PuntoGeografico(puntos.Average(p => p.Latitud), puntos.Average(p => p.Longitud));
        return new MedidaPoligono(true, Math.Abs(suma / 2), centroide);
    }

    /// <summary>
    /// Índice del primer punto que queda fuera del rectángulo envolvente del lote (findOutsidePoint del prototipo),
    /// o -1 si todos están dentro.
    /// </summary>
    public static int PuntoFueraDe(IReadOnlyList<PuntoGeografico> puntos, IReadOnlyList<PuntoGeografico> poligonoLote)
    {
        ArgumentNullException.ThrowIfNull(puntos);
        ArgumentNullException.ThrowIfNull(poligonoLote);
        if (poligonoLote.Count == 0)
        {
            return -1;
        }

        var minLng = poligonoLote.Min(p => p.Longitud);
        var maxLng = poligonoLote.Max(p => p.Longitud);
        var minLat = poligonoLote.Min(p => p.Latitud);
        var maxLat = poligonoLote.Max(p => p.Latitud);
        for (var i = 0; i < puntos.Count; i++)
        {
            var p = puntos[i];
            if (p.Longitud < minLng || p.Longitud > maxLng || p.Latitud < minLat || p.Latitud > maxLat)
            {
                return i;
            }
        }

        return -1;
    }
}
