using System.Windows;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Puente de enlace: declarado en los recursos de una vista, recibe su DataContext (<c>Data="{Binding}"</c>) y permite
/// enlazarlo con <c>Source={StaticResource ...}</c> desde elementos fuera del árbol visual, como los encabezados de un
/// DataGrid. Evita RelativeSource FindAncestor, que falla si el encabezado se crea mientras la pestaña está oculta.
/// </summary>
public sealed class ProxyEnlace : Freezable
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(object), typeof(ProxyEnlace), new PropertyMetadata(null));

    public object? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    protected override Freezable CreateInstanceCore() => new ProxyEnlace();
}
