using System.Windows;
using System.Windows.Media;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Barra redondeada con una parte llena proporcional (barras de stock y de horas de uso del prototipo):
/// <see cref="Relleno"/> ocupa <see cref="Proporcion"/> del ancho y <see cref="Resto"/> el espacio restante.
/// </summary>
public sealed class BarraProporcion : FrameworkElement
{
    public static readonly DependencyProperty ProporcionProperty = DependencyProperty.Register(
        nameof(Proporcion), typeof(double), typeof(BarraProporcion),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RellenoProperty = DependencyProperty.Register(
        nameof(Relleno), typeof(Brush), typeof(BarraProporcion),
        new FrameworkPropertyMetadata(Brushes.Green, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RestoProperty = DependencyProperty.Register(
        nameof(Resto), typeof(Brush), typeof(BarraProporcion),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fracción llena, entre 0 y 1.</summary>
    public double Proporcion
    {
        get => (double)GetValue(ProporcionProperty);
        set => SetValue(ProporcionProperty, value);
    }

    public Brush Relleno
    {
        get => (Brush)GetValue(RellenoProperty);
        set => SetValue(RellenoProperty, value);
    }

    public Brush Resto
    {
        get => (Brush)GetValue(RestoProperty);
        set => SetValue(RestoProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var radio = h / 2;
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), radio, radio));
        drawingContext.DrawRectangle(Resto, null, new Rect(0, 0, w, h));
        var lleno = w * Math.Clamp(double.IsFinite(Proporcion) ? Proporcion : 0, 0, 1);
        drawingContext.DrawRectangle(Relleno, null, new Rect(0, 0, lleno, h));
        drawingContext.Pop();
    }
}
