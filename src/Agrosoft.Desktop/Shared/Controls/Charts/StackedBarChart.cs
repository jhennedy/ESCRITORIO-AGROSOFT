using System.Globalization;
using System.Windows.Media;
using System.Windows;
using Agrosoft.Desktop.Shared.Models;

namespace Agrosoft.Desktop.Shared.Controls.Charts;

/// <summary>
/// Gráfica de barras apiladas con cuadrícula punteada y ejes, equivalente al BarChart de Recharts
/// usado en "Alertas por lote y tipo" (barCategoryGap 20 %, eje Y entero desde 0 hasta el máximo).
/// </summary>
public sealed class StackedBarChart : FrameworkElement
{
    public static readonly DependencyProperty CategoriasProperty = DependencyProperty.Register(
        nameof(Categorias), typeof(IEnumerable<CategoriaGrafico>), typeof(StackedBarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IEnumerable<SerieGrafico>), typeof(StackedBarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double TamanoTexto = 12;
    private const double LongitudMarca = 6;
    private const double SeparacionEtiqueta = 4;
    private const double HuecoCategoria = 0.2;

    private static readonly Brush BrochaTexto = Congelar(new SolidColorBrush(Colores.Parse("#475569")));
    private static readonly Pen LapizEje = Congelar(new Pen(new SolidColorBrush(Colores.Parse("#94A3B8")), 1));
    private static readonly Pen LapizCuadricula = Congelar(new Pen(new SolidColorBrush(Colores.Parse("#DCE1E8")), 1)
    {
        DashStyle = new DashStyle([3, 4], 0),
    });

    public IEnumerable<CategoriaGrafico>? Categorias
    {
        get => (IEnumerable<CategoriaGrafico>?)GetValue(CategoriasProperty);
        set => SetValue(CategoriasProperty, value);
    }

    /// <summary>Series en orden de apilado (la primera queda abajo).</summary>
    public IEnumerable<SerieGrafico>? Series
    {
        get => (IEnumerable<SerieGrafico>?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var categorias = Categorias?.ToList() ?? [];
        var series = Series?.ToList() ?? [];
        if (categorias.Count == 0 || series.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var tipografia = new Typeface(
            TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI"),
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Texto(string valor) =>
            new(valor, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tipografia, TamanoTexto, BrochaTexto, dpi);

        // Escala Y entera de 0 al máximo apilado (como allowDecimals={false} y domain={[0, max]}).
        var maximo = Math.Max(1, (int)Math.Ceiling(categorias.Max(c => c.Valores.Take(series.Count).Sum())));
        var paso = Math.Max(1, (int)Math.Ceiling(maximo / 4d));
        var marcas = Enumerable.Range(0, (maximo / paso) + 1).Select(i => i * paso).ToList();
        if (marcas[^1] < maximo)
        {
            marcas.Add(maximo);
        }

        var etiquetasY = marcas.Select(m => Texto(m.ToString(CultureInfo.InvariantCulture))).ToList();
        var altoTexto = etiquetasY[0].Height;
        var izquierda = etiquetasY.Max(t => t.Width) + SeparacionEtiqueta + LongitudMarca;
        var arriba = altoTexto / 2;
        var abajo = ActualHeight - altoTexto - SeparacionEtiqueta;
        var derecha = ActualWidth - 6;
        if (abajo <= arriba || derecha <= izquierda)
        {
            return;
        }

        double Y(double valor) => abajo - (valor / maximo * (abajo - arriba));
        var banda = (derecha - izquierda) / categorias.Count;

        // Cuadrícula punteada: líneas horizontales en cada marca y verticales en el centro de cada categoría.
        foreach (var marca in marcas.Where(m => m > 0))
        {
            drawingContext.DrawLine(LapizCuadricula, new Point(izquierda, Y(marca)), new Point(derecha, Y(marca)));
        }

        for (var i = 0; i < categorias.Count; i++)
        {
            var x = izquierda + (banda * (i + 0.5));
            drawingContext.DrawLine(LapizCuadricula, new Point(x, arriba), new Point(x, abajo));
        }

        // Barras apiladas.
        var brochas = series.Select(s => Congelar(new SolidColorBrush(Colores.Parse(s.ColorHex)))).ToList();
        var anchoBarra = banda * (1 - (2 * HuecoCategoria));
        for (var i = 0; i < categorias.Count; i++)
        {
            var x = izquierda + (banda * i) + (banda * HuecoCategoria);
            var acumulado = 0d;
            for (var s = 0; s < series.Count && s < categorias[i].Valores.Count; s++)
            {
                var valor = categorias[i].Valores[s];
                if (valor > 0)
                {
                    var superior = Y(acumulado + valor);
                    drawingContext.DrawRectangle(brochas[s], null, new Rect(x, superior, anchoBarra, Y(acumulado) - superior));
                }

                acumulado += valor;
            }
        }

        // Ejes, marcas y etiquetas.
        drawingContext.DrawLine(LapizEje, new Point(izquierda, arriba), new Point(izquierda, abajo));
        drawingContext.DrawLine(LapizEje, new Point(izquierda, abajo), new Point(derecha, abajo));
        for (var i = 0; i < marcas.Count; i++)
        {
            var y = Y(marcas[i]);
            drawingContext.DrawLine(LapizEje, new Point(izquierda - LongitudMarca, y), new Point(izquierda, y));
            var etiqueta = etiquetasY[i];
            drawingContext.DrawText(etiqueta, new Point(izquierda - LongitudMarca - SeparacionEtiqueta - etiqueta.Width, y - (etiqueta.Height / 2)));
        }

        for (var i = 0; i < categorias.Count; i++)
        {
            var etiqueta = Texto(categorias[i].Etiqueta);
            etiqueta.MaxTextWidth = Math.Max(1, banda);
            etiqueta.MaxLineCount = 1;
            etiqueta.Trimming = TextTrimming.CharacterEllipsis;
            var x = izquierda + (banda * (i + 0.5)) - (Math.Min(etiqueta.Width, banda) / 2);
            drawingContext.DrawText(etiqueta, new Point(x, abajo + SeparacionEtiqueta));
        }
    }

    private static T Congelar<T>(T recurso)
        where T : Freezable
    {
        recurso.Freeze();
        return recurso;
    }
}

/// <summary>Conversión de colores hexadecimales de los modelos de gráficas.</summary>
internal static class Colores
{
    public static Color Parse(string hex) =>
        ColorConverter.ConvertFromString(hex) is Color color ? color : System.Windows.Media.Colors.Gray;
}
