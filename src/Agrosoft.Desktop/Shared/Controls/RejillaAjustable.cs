using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Rejilla equivalente a <c>grid-template-columns: repeat(auto-fit, minmax(AnchoMinimo, 1fr))</c> con <c>gap: Separacion</c>
/// del prototipo: caben tantas columnas como permite el ancho (cada una de al menos <see cref="AnchoMinimo"/>), todas
/// del mismo ancho y llenando la fila. Como auto-fit, si hay menos elementos visibles que columnas, se reparten el ancho.
/// </summary>
public class RejillaAjustable : Panel
{
    public static readonly DependencyProperty AnchoMinimoProperty = DependencyProperty.Register(
        nameof(AnchoMinimo), typeof(double), typeof(RejillaAjustable),
        new FrameworkPropertyMetadata(175d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty SeparacionProperty = DependencyProperty.Register(
        nameof(Separacion), typeof(double), typeof(RejillaAjustable),
        new FrameworkPropertyMetadata(11d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double AnchoMinimo { get => (double)GetValue(AnchoMinimoProperty); set => SetValue(AnchoMinimoProperty, value); }
    public double Separacion { get => (double)GetValue(SeparacionProperty); set => SetValue(SeparacionProperty, value); }

    private List<UIElement> Visibles() => InternalChildren.Cast<UIElement>().Where(h => h.Visibility != Visibility.Collapsed).ToList();

    /// <summary>Número de columnas para un ancho y una cantidad de elementos visibles.</summary>
    public static int Columnas(double ancho, int elementos, double anchoMinimo, double separacion)
    {
        if (elementos == 0) return 1;
        if (double.IsInfinity(ancho)) return elementos;
        var caben = (int)Math.Floor((ancho + separacion) / (anchoMinimo + separacion));
        return Math.Clamp(caben, 1, elementos);
    }

    private double AnchoColumna(double ancho, int columnas) => Math.Max(0, (ancho - Separacion * (columnas - 1)) / columnas);

    protected override Size MeasureOverride(Size disponible)
    {
        var hijos = Visibles();
        foreach (var h in InternalChildren.Cast<UIElement>().Where(h => h.Visibility == Visibility.Collapsed)) h.Measure(new Size());
        if (hijos.Count == 0) return new Size();

        var columnas = Columnas(disponible.Width, hijos.Count, AnchoMinimo, Separacion);
        var anchoColumna = double.IsInfinity(disponible.Width) ? double.PositiveInfinity : AnchoColumna(disponible.Width, columnas);
        double alto = 0, anchoMayor = 0, altoFila = 0;
        for (var i = 0; i < hijos.Count; i++)
        {
            hijos[i].Measure(new Size(anchoColumna, double.PositiveInfinity));
            altoFila = Math.Max(altoFila, hijos[i].DesiredSize.Height);
            anchoMayor = Math.Max(anchoMayor, hijos[i].DesiredSize.Width);
            if (i % columnas == columnas - 1 || i == hijos.Count - 1)
            {
                alto += altoFila + (alto > 0 ? Separacion : 0);
                altoFila = 0;
            }
        }
        var ancho = double.IsInfinity(disponible.Width)
            ? anchoMayor * columnas + Separacion * (columnas - 1)
            : disponible.Width;
        return new Size(ancho, alto);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var hijos = Visibles();
        if (hijos.Count == 0) return final;
        var columnas = Columnas(final.Width, hijos.Count, AnchoMinimo, Separacion);
        var anchoColumna = AnchoColumna(final.Width, columnas);
        double y = 0;
        for (var inicio = 0; inicio < hijos.Count; inicio += columnas)
        {
            var fila = hijos.Skip(inicio).Take(columnas).ToList();
            var altoFila = fila.Max(h => h.DesiredSize.Height);
            for (var c = 0; c < fila.Count; c++)
                fila[c].Arrange(new Rect(c * (anchoColumna + Separacion), y, anchoColumna, altoFila));
            y += altoFila + Separacion;
        }
        return final;
    }
}
