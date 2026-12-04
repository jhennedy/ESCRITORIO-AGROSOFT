using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Tabla de solo lectura con filas de texto (SimpleTable del prototipo): borde #e2e8f0 radio 9, encabezado #f8fafc
/// en mayúsculas 11 px #64748b, celdas 11 px #475569 con separador #f1f5f9, ancho mínimo 540 y desplazamiento
/// horizontal propio. <see cref="Encabezados"/> separa las columnas con "|"; cada fila es un string[].
/// </summary>
public sealed class TablaSimple : ContentControl
{
    public static readonly DependencyProperty EncabezadosProperty = DependencyProperty.Register(
        nameof(Encabezados), typeof(string), typeof(TablaSimple), new PropertyMetadata(string.Empty, AlCambiar));

    public static readonly DependencyProperty FilasProperty = DependencyProperty.Register(
        nameof(Filas), typeof(IEnumerable), typeof(TablaSimple), new PropertyMetadata(null, AlCambiar));

    private static readonly Brush Borde = Congelar(new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)));
    private static readonly Brush Separador = Congelar(new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)));
    private static readonly Brush FondoEncabezado = Congelar(new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)));
    private static readonly Brush TextoEncabezado = Congelar(new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)));
    private static readonly Brush TextoCelda = Congelar(new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69)));

    public TablaSimple() => Focusable = false;

    public string Encabezados
    {
        get => (string)GetValue(EncabezadosProperty);
        set => SetValue(EncabezadosProperty, value);
    }

    public IEnumerable? Filas
    {
        get => (IEnumerable?)GetValue(FilasProperty);
        set => SetValue(FilasProperty, value);
    }

    private static void AlCambiar(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((TablaSimple)d).Construir();

    private void Construir()
    {
        var titulos = (Encabezados ?? string.Empty).Split('|');
        var filas = Filas?.OfType<string[]>().ToList() ?? [];
        var grid = new Grid { MinWidth = 540, Background = Brushes.White };
        foreach (var _ in titulos)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        }

        // La última columna ocupa el resto del ancho.
        grid.ColumnDefinitions[^1].Width = new GridLength(1, GridUnitType.Star);
        for (var f = 0; f <= filas.Count; f++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var fondo = new Border
            {
                Background = f == 0 ? FondoEncabezado : Brushes.White,
                BorderBrush = Separador,
                BorderThickness = new Thickness(0, f == 0 ? 0 : 1, 0, 0),
            };
            Grid.SetRow(fondo, f);
            Grid.SetColumnSpan(fondo, titulos.Length);
            grid.Children.Add(fondo);
            for (var c = 0; c < titulos.Length; c++)
            {
                var texto = f == 0 ? titulos[c] : (c < filas[f - 1].Length ? filas[f - 1][c] : string.Empty);
                var celda = new TextBlock
                {
                    Text = texto,
                    Margin = new Thickness(12, 11, 12, 11),
                    FontSize = 11,
                    FontWeight = f == 0 ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = f == 0 ? TextoEncabezado : TextoCelda,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetRow(celda, f);
                Grid.SetColumn(celda, c);
                grid.Children.Add(celda);
            }
        }

        var visor = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = grid,
        };
        ScrollAssist.SetReenviarRueda(visor, true);
        Content = new Border
        {
            BorderBrush = Borde,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            ClipToBounds = true,
            Padding = new Thickness(0),
            Child = visor,
        };
        AutomationProperties.SetName(this, titulos[0]);
    }

    private static T Congelar<T>(T recurso)
        where T : Freezable
    {
        recurso.Freeze();
        return recurso;
    }
}
