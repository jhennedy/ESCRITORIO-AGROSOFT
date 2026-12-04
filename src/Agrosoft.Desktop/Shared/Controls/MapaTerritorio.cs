using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Mapa esquemático de lotes, sublotes, puntos y sensores (PolygonMap de DetalleUnidad.tsx).
/// El prototipo no usa un mapa real: dibuja figuras en posiciones porcentuales sobre un fondo con cuadrícula.
/// Se replica igual, con las mismas posiciones, colores y tamaños.
/// </summary>
public sealed class MapaTerritorio : FrameworkElement
{
    public static readonly DependencyProperty LotesProperty = DependencyProperty.Register(
        nameof(Lotes), typeof(IEnumerable), typeof(MapaTerritorio),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, AlCambiarColeccion));

    public static readonly DependencyProperty SublotesProperty = DependencyProperty.Register(
        nameof(Sublotes), typeof(IEnumerable), typeof(MapaTerritorio),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, AlCambiarColeccion));

    public static readonly DependencyProperty PuntosProperty = DependencyProperty.Register(
        nameof(Puntos), typeof(int), typeof(MapaTerritorio),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MostrarReferenciaProperty = DependencyProperty.Register(
        nameof(MostrarReferencia), typeof(bool), typeof(MapaTerritorio),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Fondo = Congelar(new LinearGradientBrush(
        Color.FromRgb(0xEC, 0xFD, 0xF5), Color.FromRgb(0xE0, 0xF2, 0xFE), 45));
    private static readonly Pen Cuadricula = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromArgb(0x73, 0xCB, 0xD5, 0xE1))), 1));
    private static readonly Pen Borde = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1))), 1));
    private static readonly Pen BordeLote = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A))), 2));
    private static readonly Brush RellenoLote = Congelar(new SolidColorBrush(Color.FromArgb(0x29, 0x22, 0xC5, 0x5E)));
    private static readonly Pen BordeReferencia = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8))), 2));
    private static readonly Brush RellenoReferencia = Congelar(new SolidColorBrush(Color.FromArgb(0x21, 0x94, 0xA3, 0xB8)));
    private static readonly Brush TextoLote = Congelar(new SolidColorBrush(Color.FromRgb(0x14, 0x53, 0x2D)));
    private static readonly Brush TextoSublote = Congelar(new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69)));
    private static readonly Brush Verde = Congelar(new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)));
    private static readonly Brush Centro = Congelar(new SolidColorBrush(Color.FromRgb(0x14, 0x53, 0x2D)));
    private static readonly Brush Sensor = Congelar(new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7)));
    private static readonly Pen BordeBlanco = Congelar(new Pen(Brushes.White, 2));
    private static readonly Pen BordeBlancoGrueso = Congelar(new Pen(Brushes.White, 3));
    private static readonly Pen SombraEtiqueta = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromArgb(0x1F, 0, 0, 0))), 1));
    private static readonly Geometry Pin = Geometry.Parse(
        "M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0 M12 7a3 3 0 1 0 0 6 3 3 0 1 0 0-6");

    public MapaTerritorio()
    {
        MinHeight = 330;
        SnapsToDevicePixels = true;
    }

    /// <summary>Nombres de los lotes.</summary>
    public IEnumerable? Lotes
    {
        get => (IEnumerable?)GetValue(LotesProperty);
        set => SetValue(LotesProperty, value);
    }

    /// <summary>Nombres de los sublotes (se dibujan hasta 4).</summary>
    public IEnumerable? Sublotes
    {
        get => (IEnumerable?)GetValue(SublotesProperty);
        set => SetValue(SublotesProperty, value);
    }

    /// <summary>Cantidad de vértices numerados que se están editando en un formulario.</summary>
    public int Puntos
    {
        get => (int)GetValue(PuntosProperty);
        set => SetValue(PuntosProperty, value);
    }

    /// <summary>Muestra el contorno gris del lote de referencia (formulario de sublote).</summary>
    public bool MostrarReferencia
    {
        get => (bool)GetValue(MostrarReferenciaProperty);
        set => SetValue(MostrarReferenciaProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width, MinHeight);

    protected override void OnRender(DrawingContext dc)
    {
        ArgumentNullException.ThrowIfNull(dc);
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var marco = new RectangleGeometry(new Rect(0, 0, w, h), 10, 10);
        dc.PushClip(marco);
        dc.DrawRectangle(Fondo, null, new Rect(0, 0, w, h));
        for (double x = 32; x < w; x += 32)
        {
            dc.DrawLine(Cuadricula, new Point(x + 0.5, 0), new Point(x + 0.5, h));
        }

        for (double y = 32; y < h; y += 32)
        {
            dc.DrawLine(Cuadricula, new Point(0, y + 0.5), new Point(w, y + 0.5));
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (MostrarReferencia && w > 76 && h > 90)
        {
            var r = new Rect(38, 45, w - 76, h - 90);
            dc.DrawRoundedRectangle(RellenoReferencia, BordeReferencia, r, r.Width * 0.22, r.Height * 0.28);
        }

        var lotes = Textos(Lotes);
        for (var i = 0; i < lotes.Count; i++)
        {
            var r = new Rect(w * (0.10 + i * 0.27), h * (0.18 + (i % 2) * 0.32), w * 0.25, h * 0.35);
            dc.DrawRoundedRectangle(RellenoLote, BordeLote, r, Math.Min(r.Width, r.Height) * 0.28, Math.Min(r.Width, r.Height) * 0.28);
            var texto = Texto(lotes[i], 11, FontWeights.Bold, TextoLote, dpi);
            texto.MaxTextWidth = Math.Max(1, r.Width - 8);
            texto.TextAlignment = TextAlignment.Center;
            dc.DrawText(texto, new Point(r.X + 4, r.Y + (r.Height - texto.Height) / 2));
        }

        var sublotes = Textos(Sublotes).Take(4).ToList();
        for (var i = 0; i < sublotes.Count; i++)
        {
            var texto = Texto(sublotes[i], 9, FontWeights.Normal, TextoSublote, dpi);
            var ancho = texto.Width + 14;
            var alto = texto.Height + 6;
            var x = w * (0.15 + i * 0.18);
            var y = h - h * (0.14 + (i % 2) * 0.12) - alto;
            dc.DrawRoundedRectangle(Brushes.White, SombraEtiqueta, new Rect(x, y, ancho, alto), 5, 5);
            dc.DrawText(texto, new Point(x + 7, y + 3));
        }

        for (var i = 0; i < Puntos; i++)
        {
            var c = new Point(w * (0.18 + (i % 3) * 0.27) + 9, h * (0.22 + (i / 3) * 0.34) + 9);
            dc.DrawEllipse(Verde, BordeBlancoGrueso, c, 9, 9);
            var numero = Texto((i + 1).ToString(CultureInfo.InvariantCulture), 8, FontWeights.Bold, Brushes.White, dpi);
            dc.DrawText(numero, new Point(c.X - numero.Width / 2, c.Y - numero.Height / 2));
        }

        if (lotes.Count > 0 || Puntos > 0 || MostrarReferencia)
        {
            dc.DrawEllipse(Centro, BordeBlanco, new Point(w / 2, h / 2), 6, 6);
        }

        var pinPen = new Pen(Sensor, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        for (var i = 0; i < Math.Min(3, lotes.Count); i++)
        {
            var x = w - w * (0.16 + i * 0.18) - 17;
            var y = h * (0.20 + i * 0.15);
            dc.PushTransform(new MatrixTransform(17.0 / 24, 0, 0, 17.0 / 24, x, y));
            dc.DrawGeometry(null, pinPen, Pin);
            dc.Pop();
        }

        dc.Pop();
        dc.DrawRoundedRectangle(null, Borde, new Rect(0.5, 0.5, w - 1, h - 1), 10, 10);
    }

    private static List<string> Textos(IEnumerable? origen) =>
        origen?.Cast<object?>().Select(o => o?.ToString() ?? string.Empty).ToList() ?? [];

    private FormattedText Texto(string texto, double tamano, FontWeight peso, Brush tinta, double dpi) =>
        new(texto, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, peso, FontStretches.Normal),
            tamano, tinta, dpi);

    private static void AlCambiarColeccion(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var mapa = (MapaTerritorio)d;
        if (e.OldValue is INotifyCollectionChanged anterior)
        {
            anterior.CollectionChanged -= mapa.AlCambiarElementos;
        }

        if (e.NewValue is INotifyCollectionChanged nueva)
        {
            nueva.CollectionChanged += mapa.AlCambiarElementos;
        }
    }

    private void AlCambiarElementos(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private static T Congelar<T>(T recurso)
        where T : Freezable
    {
        recurso.Freeze();
        return recurso;
    }
}
