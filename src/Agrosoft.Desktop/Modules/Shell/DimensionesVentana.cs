namespace Agrosoft.Desktop.Modules.Shell;

/// <summary>
/// Tamaño inicial y mínimo de la ventana principal según el área de trabajo del monitor.
/// </summary>
/// <remarks>
/// La ventana nunca debe ser más alta o más ancha que el área visible: si lo es, la parte inferior queda
/// fuera de la pantalla y el contenido no se puede alcanzar con el desplazamiento (causa 1 del diagnóstico).
/// </remarks>
public static class DimensionesVentana
{
    /// <summary>Tamaño preferido (diseño del prototipo a 1366 × 820).</summary>
    public const double AnchoPreferido = 1366;

    public const double AltoPreferido = 820;

    /// <summary>Mínimos: menú lateral de 256 px más un área de contenido utilizable.</summary>
    public const double AnchoMinimo = 1000;

    public const double AltoMinimo = 600;

    /// <summary>Fracción del área de trabajo que ocupa la ventana como máximo al abrirse.</summary>
    public const double FraccionMaxima = 0.95;

    public static (double Ancho, double Alto, double AnchoMinimo, double AltoMinimo) Calcular(double anchoTrabajo, double altoTrabajo)
    {
        var ancho = Math.Min(AnchoPreferido, Math.Floor(anchoTrabajo * FraccionMaxima));
        var alto = Math.Min(AltoPreferido, Math.Floor(altoTrabajo * FraccionMaxima));
        return (ancho, alto, Math.Min(AnchoMinimo, ancho), Math.Min(AltoMinimo, alto));
    }
}
