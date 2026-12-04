using System.Windows.Media;
using System.Windows;
using Agrosoft.Desktop.Shared.Models;

namespace Agrosoft.Desktop.Shared.Controls.Charts;

/// <summary>
/// Gráfica de anillo equivalente a &lt;Pie innerRadius outerRadius startAngle endAngle paddingAngle&gt; de Recharts.
/// </summary>
/// <remarks>
/// Los ángulos siguen la convención de Recharts: grados en sentido antihorario desde las 3 en punto.
/// El anillo recorre los 360° en sentido horario a partir de <see cref="AnguloInicio"/>.
/// </remarks>
public sealed class DonutChart : FrameworkElement
{
    public static readonly DependencyProperty SegmentosProperty = DependencyProperty.Register(
        nameof(Segmentos), typeof(IEnumerable<SegmentoGrafico>), typeof(DonutChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RadioInteriorProperty = DependencyProperty.Register(
        nameof(RadioInterior), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(74d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RadioExteriorProperty = DependencyProperty.Register(
        nameof(RadioExterior), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(110d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AnguloInicioProperty = DependencyProperty.Register(
        nameof(AnguloInicio), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(90d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AnguloSeparacionProperty = DependencyProperty.Register(
        nameof(AnguloSeparacion), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CentroVerticalProperty = DependencyProperty.Register(
        nameof(CentroVertical), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(0.5d, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<SegmentoGrafico>? Segmentos
    {
        get => (IEnumerable<SegmentoGrafico>?)GetValue(SegmentosProperty);
        set => SetValue(SegmentosProperty, value);
    }

    public double RadioInterior
    {
        get => (double)GetValue(RadioInteriorProperty);
        set => SetValue(RadioInteriorProperty, value);
    }

    public double RadioExterior
    {
        get => (double)GetValue(RadioExteriorProperty);
        set => SetValue(RadioExteriorProperty, value);
    }

    /// <summary>Ángulo inicial (startAngle de Recharts).</summary>
    public double AnguloInicio
    {
        get => (double)GetValue(AnguloInicioProperty);
        set => SetValue(AnguloInicioProperty, value);
    }

    /// <summary>Separación entre porciones en grados (paddingAngle de Recharts).</summary>
    public double AnguloSeparacion
    {
        get => (double)GetValue(AnguloSeparacionProperty);
        set => SetValue(AnguloSeparacionProperty, value);
    }

    /// <summary>Posición vertical del centro como fracción de la altura (cy="47%" → 0.47).</summary>
    public double CentroVertical
    {
        get => (double)GetValue(CentroVerticalProperty);
        set => SetValue(CentroVerticalProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var segmentos = Segmentos?.Where(s => s.Valor > 0).ToList() ?? [];
        var total = segmentos.Sum(s => s.Valor);
        if (total <= 0 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var centro = new Point(ActualWidth / 2, ActualHeight * CentroVertical);
        var separacion = segmentos.Count > 1 ? AnguloSeparacion : 0;
        var disponible = 360 - (separacion * segmentos.Count);
        var angulo = AnguloInicio;

        foreach (var segmento in segmentos)
        {
            var barrido = segmento.Valor / total * disponible;
            var relleno = new SolidColorBrush(Colores.Parse(segmento.ColorHex));
            relleno.Freeze();
            drawingContext.DrawGeometry(relleno, null, CrearSector(centro, angulo, angulo - barrido));
            angulo -= barrido + separacion;
        }
    }

    private StreamGeometry CrearSector(Point centro, double desde, double hasta)
    {
        // Un barrido completo de 360° no se puede dibujar con un solo ArcSegment.
        if (Math.Abs(desde - hasta) >= 359.999)
        {
            hasta = desde - 359.999;
        }

        var grande = Math.Abs(desde - hasta) > 180;
        var geometria = new StreamGeometry();
        using (var ctx = geometria.Open())
        {
            ctx.BeginFigure(Punto(centro, RadioExterior, desde), isFilled: true, isClosed: true);
            ctx.ArcTo(Punto(centro, RadioExterior, hasta), new Size(RadioExterior, RadioExterior), 0, grande,
                SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
            ctx.LineTo(Punto(centro, RadioInterior, hasta), isStroked: false, isSmoothJoin: false);
            ctx.ArcTo(Punto(centro, RadioInterior, desde), new Size(RadioInterior, RadioInterior), 0, grande,
                SweepDirection.Counterclockwise, isStroked: false, isSmoothJoin: false);
        }

        geometria.Freeze();
        return geometria;
    }

    private static Point Punto(Point centro, double radio, double grados)
    {
        var radianes = grados * Math.PI / 180;
        return new Point(centro.X + (radio * Math.Cos(radianes)), centro.Y - (radio * Math.Sin(radianes)));
    }
}
