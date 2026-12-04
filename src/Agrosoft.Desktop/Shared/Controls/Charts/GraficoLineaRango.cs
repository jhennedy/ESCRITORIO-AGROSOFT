using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Agrosoft.Core.Sensors;

namespace Agrosoft.Desktop.Shared.Controls.Charts;

/// <summary>
/// Gráfica de línea con la franja del rango óptimo, equivalente al LineChart del detalle de sensor (Sensores.tsx):
/// cuadrícula horizontal punteada, ReferenceArea verde entre el mínimo y el máximo, líneas de referencia rotuladas
/// "Máx." y "Mín.", línea suavizada y puntos rojos (más grandes) cuando la lectura sale del rango.
/// </summary>
public sealed class GraficoLineaRango : FrameworkElement
{
    public static readonly DependencyProperty PuntosProperty = DependencyProperty.Register(
        nameof(Puntos), typeof(IEnumerable<PuntoHistorico>), typeof(GraficoLineaRango),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinimoProperty = DependencyProperty.Register(
        nameof(Minimo), typeof(double), typeof(GraficoLineaRango), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximoProperty = DependencyProperty.Register(
        nameof(Maximo), typeof(double), typeof(GraficoLineaRango), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MedidaProperty = DependencyProperty.Register(
        nameof(Medida), typeof(string), typeof(GraficoLineaRango), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double TamanoTexto = 9;
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");
    private static readonly Brush BrochaTexto = Congelar(new SolidColorBrush(Color.FromRgb(0x8A, 0x93, 0x8D)));
    private static readonly Brush BrochaRotulo = Congelar(new SolidColorBrush(Color.FromRgb(0x6D, 0x88, 0x75)));
    private static readonly Brush BrochaFranja = Congelar(new SolidColorBrush(Color.FromArgb(0xB8, 0xDF, 0xF1, 0xE3)));
    private static readonly Brush BrochaLinea = Congelar(new SolidColorBrush(Color.FromRgb(0x2F, 0x6B, 0x3F)));
    private static readonly Brush BrochaFuera = Congelar(new SolidColorBrush(Color.FromRgb(0xC7, 0x35, 0x35)));
    private static readonly Pen LapizCuadricula = Congelar(new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xE8)), 1) { DashStyle = new DashStyle([3, 3], 0) });
    private static readonly Pen LapizReferencia = Congelar(new Pen(new SolidColorBrush(Color.FromRgb(0x78, 0xA9, 0x86)), 1) { DashStyle = new DashStyle([4, 4], 0) });
    private static readonly Pen LapizEje = Congelar(new Pen(new SolidColorBrush(Color.FromRgb(0xDF, 0xE4, 0xDF)), 1));
    private static readonly Pen LapizSerie = Congelar(new Pen(BrochaLinea, 2.2) { LineJoin = PenLineJoin.Round });
    private static readonly Pen LapizPunto = Congelar(new Pen(Brushes.White, 1.5));

    public IEnumerable<PuntoHistorico>? Puntos
    {
        get => (IEnumerable<PuntoHistorico>?)GetValue(PuntosProperty);
        set => SetValue(PuntosProperty, value);
    }

    public double Minimo
    {
        get => (double)GetValue(MinimoProperty);
        set => SetValue(MinimoProperty, value);
    }

    public double Maximo
    {
        get => (double)GetValue(MaximoProperty);
        set => SetValue(MaximoProperty, value);
    }

    public string Medida
    {
        get => (string)GetValue(MedidaProperty);
        set => SetValue(MedidaProperty, value);
    }

    /// <summary>Escala del eje Y con un paso "redondo" (1, 2, 2,5 o 5 × 10ⁿ) que cubre los datos y el rango.</summary>
    public static (double Desde, double Hasta, double Paso) Escala(IReadOnlyList<double> valores, double minimo, double maximo)
    {
        ArgumentNullException.ThrowIfNull(valores);
        var bajo = valores.Append(minimo).Min();
        var alto = valores.Append(maximo).Max();
        if (alto <= bajo)
        {
            alto = bajo + 1;
        }

        var bruto = (alto - bajo) / 4;
        var potencia = Math.Pow(10, Math.Floor(Math.Log10(bruto)));
        var paso = new[] { 1, 2, 2.5, 5, 10 }.Select(f => f * potencia).First(p => p >= bruto);
        return (Math.Floor(bajo / paso) * paso, Math.Ceiling(alto / paso) * paso, paso);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var puntos = Puntos?.ToList() ?? [];
        if (puntos.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var tipografia = new Typeface(
            TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Texto(string valor, Brush brocha) => new(valor, Cultura, FlowDirection.LeftToRight, tipografia, TamanoTexto, brocha, dpi);
        string Numero(double v) => v.ToString("#,0.##", Cultura);

        var (desde, hasta, paso) = Escala(puntos.Select(p => p.Valor).ToList(), Minimo, Maximo);
        var marcas = new List<double>();
        for (var v = desde; v <= hasta + (paso / 2); v += paso)
        {
            marcas.Add(v);
        }

        var etiquetas = marcas.Select(m => Texto($"{Numero(m)} {Medida}".Trim(), BrochaTexto)).ToList();
        var izquierda = etiquetas.Max(e => e.Width) + 8;
        var arriba = 14d;
        var abajo = ActualHeight - etiquetas[0].Height - 8;
        var derecha = ActualWidth - 18;
        if (abajo <= arriba || derecha <= izquierda)
        {
            return;
        }

        double Y(double valor) => abajo - ((valor - desde) / (hasta - desde) * (abajo - arriba));
        double X(int indice) => puntos.Count == 1 ? (izquierda + derecha) / 2 : izquierda + (indice * (derecha - izquierda) / (puntos.Count - 1));

        for (var i = 0; i < marcas.Count; i++)
        {
            var y = Y(marcas[i]);
            drawingContext.DrawLine(LapizCuadricula, new Point(izquierda, y), new Point(derecha, y));
            drawingContext.DrawText(etiquetas[i], new Point(izquierda - 8 - etiquetas[i].Width, y - (etiquetas[i].Height / 2)));
        }

        // Rango óptimo y líneas de referencia.
        var yMax = Y(Maximo);
        var yMin = Y(Minimo);
        drawingContext.DrawRectangle(BrochaFranja, null, new Rect(new Point(izquierda, yMax), new Point(derecha, yMin)));
        drawingContext.DrawLine(LapizReferencia, new Point(izquierda, yMax), new Point(derecha, yMax));
        drawingContext.DrawLine(LapizReferencia, new Point(izquierda, yMin), new Point(derecha, yMin));
        var rotuloMax = Texto($"Máx. {Numero(Maximo)} {Medida}".Trim(), BrochaRotulo);
        var rotuloMin = Texto($"Mín. {Numero(Minimo)} {Medida}".Trim(), BrochaRotulo);
        drawingContext.DrawText(rotuloMax, new Point(derecha - rotuloMax.Width - 5, yMax + 4));
        drawingContext.DrawText(rotuloMin, new Point(derecha - rotuloMin.Width - 5, yMin - rotuloMin.Height - 4));

        // Eje X y etiquetas.
        // Con muchos puntos (gráfica en tiempo real) se omiten las horas que se encimarían con la anterior.
        drawingContext.DrawLine(LapizEje, new Point(izquierda, abajo), new Point(derecha, abajo));
        var finAnterior = double.NegativeInfinity;
        for (var i = 0; i < puntos.Count; i++)
        {
            var etiqueta = Texto(puntos[i].Hora, BrochaTexto);
            var inicio = X(i) - (etiqueta.Width / 2);
            if (inicio < finAnterior + 6)
            {
                continue;
            }

            drawingContext.DrawText(etiqueta, new Point(inicio, abajo + 6));
            finAnterior = inicio + etiqueta.Width;
        }

        // Línea suavizada (Catmull-Rom convertida a curvas de Bézier, similar a type="monotone").
        var coordenadas = puntos.Select((p, i) => new Point(X(i), Y(p.Valor))).ToList();
        var geometria = new StreamGeometry();
        using (var contexto = geometria.Open())
        {
            contexto.BeginFigure(coordenadas[0], false, false);
            for (var i = 0; i < coordenadas.Count - 1; i++)
            {
                var p0 = coordenadas[Math.Max(0, i - 1)];
                var p1 = coordenadas[i];
                var p2 = coordenadas[i + 1];
                var p3 = coordenadas[Math.Min(coordenadas.Count - 1, i + 2)];
                var c1 = new Point(p1.X + ((p2.X - p0.X) / 6), p1.Y + ((p2.Y - p0.Y) / 6));
                var c2 = new Point(p2.X - ((p3.X - p1.X) / 6), p2.Y - ((p3.Y - p1.Y) / 6));
                contexto.BezierTo(c1, c2, p2, true, true);
            }
        }

        geometria.Freeze();
        drawingContext.DrawGeometry(null, LapizSerie, geometria);

        for (var i = 0; i < puntos.Count; i++)
        {
            var fuera = puntos[i].Valor > Maximo || puntos[i].Valor < Minimo;
            drawingContext.DrawEllipse(fuera ? BrochaFuera : BrochaLinea, LapizPunto, coordenadas[i], fuera ? 4 : 2.5, fuera ? 4 : 2.5);
        }
    }

    private static T Congelar<T>(T recurso)
        where T : Freezable
    {
        recurso.Freeze();
        return recurso;
    }
}
