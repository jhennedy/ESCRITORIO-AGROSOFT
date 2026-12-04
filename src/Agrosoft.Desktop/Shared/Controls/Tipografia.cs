using System.Windows;
using System.Windows.Documents;
using System.Windows.Shapes;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Espaciado entre letras (letter-spacing del prototipo), que el TextBlock de WPF no tiene.
/// Uso: <c>&lt;TextBlock ctl:Tipografia.Texto="SISTEMA AGRÍCOLA" ctl:Tipografia.Espaciado="0.12" /&gt;</c>.
/// <c>Espaciado</c> va en em, como en CSS: 0.12 equivale a <c>letterSpacing: '0.12em'</c>.
/// </summary>
public static class Tipografia
{
    public static readonly DependencyProperty TextoProperty = DependencyProperty.RegisterAttached(
        "Texto", typeof(string), typeof(Tipografia), new PropertyMetadata(null, Reconstruir));

    public static readonly DependencyProperty EspaciadoProperty = DependencyProperty.RegisterAttached(
        "Espaciado", typeof(double), typeof(Tipografia), new PropertyMetadata(0d, Reconstruir));

    /// <summary>
    /// Interlineado propio, como factor del tamaño de letra (line-height de CSS): 1 equivale a <c>lineHeight: 1</c>.
    /// Se hereda: puesto en una celda o un panel vale para todos sus textos.
    /// La ventana principal lo fija en 1,5 para todo (ver <see cref="InterlineadoPrototipo"/>).
    /// </summary>
    public static readonly DependencyProperty InterlineadoProperty = DependencyProperty.RegisterAttached(
        "Interlineado", typeof(double), typeof(Tipografia), new FrameworkPropertyMetadata(double.NaN,
            FrameworkPropertyMetadataOptions.Inherits,
            (d, _) => { if (d is TextBlock bloque) InterlineadoPrototipo.AlCambiar(bloque); }));

    public static double GetInterlineado(DependencyObject d) => (double)d.GetValue(InterlineadoProperty);
    public static void SetInterlineado(DependencyObject d, double valor) => d.SetValue(InterlineadoProperty, valor);

    public static string? GetTexto(DependencyObject d) => (string?)d.GetValue(TextoProperty);
    public static void SetTexto(DependencyObject d, string? valor) => d.SetValue(TextoProperty, valor);
    public static double GetEspaciado(DependencyObject d) => (double)d.GetValue(EspaciadoProperty);
    public static void SetEspaciado(DependencyObject d, double valor) => d.SetValue(EspaciadoProperty, valor);

    private static void Reconstruir(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock bloque) return;
        // El tamaño de letra puede llegar después (estilos): se recalcula al cargar.
        bloque.Loaded -= AlCargar;
        bloque.Loaded += AlCargar;
        Aplicar(bloque);
    }

    private static void AlCargar(object sender, RoutedEventArgs e) => Aplicar((TextBlock)sender);

    private static void Aplicar(TextBlock bloque)
    {
        var texto = GetTexto(bloque) ?? string.Empty;
        var ancho = GetEspaciado(bloque) * bloque.FontSize;
        bloque.Inlines.Clear();
        if (ancho == 0) { bloque.Inlines.Add(new Run(texto)); return; }
        // Cada letra seguida de un hueco del ancho pedido; el hueco no tiene alto, así no altera la línea.
        foreach (var letra in texto)
        {
            bloque.Inlines.Add(new Run(letra.ToString()));
            bloque.Inlines.Add(new InlineUIContainer(new Rectangle { Width = ancho, Height = 0 }));
        }
    }
}

/// <summary>
/// Interlineado del prototipo: Tailwind fija <c>line-height: 1.5</c> en todo el documento, mientras que WPF usa el
/// interlineado propio de la fuente (≈1,2). Todo TextBlock sin interlineado propio usa 1,5 × su tamaño de letra.
/// </summary>
/// <remarks>
/// La ventana principal hereda <see cref="Tipografia.InterlineadoProperty"/> = 1,5 a todos sus textos; el valor se
/// aplica cuando el texto entra en la ventana (antes de medirse) y otra vez al cargarse, por si su tamaño de letra
/// llegó después. Un <c>LineHeight</c> propio o un <c>Tipografia.Interlineado</c> más cercano mandan. Si el texto tiene
/// trozos con letra más grande que la suya (un valor grande y su unidad), no se toca, para no recortarlos.
/// </remarks>
public static class InterlineadoPrototipo
{
    public const double Factor = 1.5;

    /// <summary>Activa el interlineado del prototipo en una ventana y todo su contenido.</summary>
    public static void Activar(Window ventana) => Tipografia.SetInterlineado(ventana, Factor);

    internal static void AlCambiar(TextBlock bloque)
    {
        Aplicar(bloque);
        bloque.Loaded -= AlCargar;
        bloque.Loaded += AlCargar;
    }

    private static void AlCargar(object sender, RoutedEventArgs e) => Aplicar((TextBlock)sender);

    public static void Aplicar(TextBlock bloque)
    {
        var propio = Tipografia.GetInterlineado(bloque);
        if (double.IsNaN(propio)) return;
        var origen = DependencyPropertyHelper.GetValueSource(bloque, TextBlock.LineHeightProperty).BaseValueSource;
        if (origen != BaseValueSource.Default) return;
        foreach (var trozo in bloque.Inlines)
            if (trozo.FontSize > bloque.FontSize) return;
        var alto = bloque.FontSize * propio;
        if (bloque.LineHeight == alto) return;
        bloque.SetCurrentValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
        bloque.SetCurrentValue(TextBlock.LineHeightProperty, alto);
    }
}
