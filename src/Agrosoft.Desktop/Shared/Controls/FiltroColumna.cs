using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Encabezado de columna filtrable (SelectFilterHeader / FilterHeader del prototipo): texto en mayúsculas,
/// flecha, punto verde cuando hay filtro activo y menú desplegable con las opciones.
/// </summary>
public class FiltroColumna : Control
{
    public static readonly DependencyProperty EtiquetaProperty = DependencyProperty.Register(
        nameof(Etiqueta), typeof(string), typeof(FiltroColumna), new PropertyMetadata(string.Empty));

    /// <summary>Opciones del filtro (OpcionFiltro). La primera es "Todos" y desactiva el filtro.</summary>
    public static readonly DependencyProperty OpcionesProperty = DependencyProperty.Register(
        nameof(Opciones), typeof(IEnumerable), typeof(FiltroColumna), new PropertyMetadata(null));

    public static readonly DependencyProperty SeleccionProperty = DependencyProperty.Register(
        nameof(Seleccion), typeof(string), typeof(FiltroColumna),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, AlCambiarSeleccion));

    public static readonly DependencyProperty EstaActivoProperty = DependencyProperty.Register(
        nameof(EstaActivo), typeof(bool), typeof(FiltroColumna), new PropertyMetadata(false));

    public static readonly DependencyProperty EstaAbiertoProperty = DependencyProperty.Register(
        nameof(EstaAbierto), typeof(bool), typeof(FiltroColumna), new PropertyMetadata(false));

    /// <summary>
    /// Variante «píldora» de Inventario (inventory-filter-trigger): fondo #eef2f1 siempre visible y triángulo ▾ / ▴.
    /// </summary>
    public static readonly DependencyProperty EsPildoraProperty = DependencyProperty.Register(
        nameof(EsPildora), typeof(bool), typeof(FiltroColumna), new PropertyMetadata(false));

    public bool EsPildora
    {
        get => (bool)GetValue(EsPildoraProperty);
        set => SetValue(EsPildoraProperty, value);
    }

    public FiltroColumna()
    {
        ElegirCommand = new RelayCommand<string>(valor =>
        {
            Seleccion = valor ?? string.Empty;
            EstaAbierto = false;
        });
    }

    public string Etiqueta
    {
        get => (string)GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    public IEnumerable? Opciones
    {
        get => (IEnumerable?)GetValue(OpcionesProperty);
        set => SetValue(OpcionesProperty, value);
    }

    public string Seleccion
    {
        get => (string)GetValue(SeleccionProperty);
        set => SetValue(SeleccionProperty, value);
    }

    /// <summary>True cuando la selección no es la primera opción ("Todos").</summary>
    public bool EstaActivo
    {
        get => (bool)GetValue(EstaActivoProperty);
        private set => SetValue(EstaActivoProperty, value);
    }

    public bool EstaAbierto
    {
        get => (bool)GetValue(EstaAbiertoProperty);
        set => SetValue(EstaAbiertoProperty, value);
    }

    public ICommand ElegirCommand { get; }

    private static void AlCambiarSeleccion(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var filtro = (FiltroColumna)d;
        var primera = filtro.Opciones?.OfType<OpcionFiltro>().FirstOrDefault()?.Valor ?? string.Empty;
        filtro.EstaActivo = !string.Equals(e.NewValue as string, primera, StringComparison.Ordinal);
    }
}

/// <summary>Opción de un filtro de columna o de un selector.</summary>
public sealed record OpcionFiltro(string Valor, string Texto)
{
    public static IReadOnlyList<OpcionFiltro> DesdeTextos(string todos, IEnumerable<string> valores) =>
        [new("todos", todos), .. valores.Distinct().Select(v => new OpcionFiltro(v, v))];
}
