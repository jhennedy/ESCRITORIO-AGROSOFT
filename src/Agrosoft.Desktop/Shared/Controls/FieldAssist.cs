using System.Windows.Media;
using System.Windows;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Propiedades adjuntas para los campos de formulario del prototipo: ícono a la izquierda y texto de ayuda.
/// </summary>
public static class FieldAssist
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(Geometry), typeof(FieldAssist), new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.RegisterAttached(
        "Placeholder", typeof(string), typeof(FieldAssist), new FrameworkPropertyMetadata(string.Empty));

    public static Geometry? GetIcon(DependencyObject element) => (Geometry?)element.GetValue(IconProperty);

    public static void SetIcon(DependencyObject element, Geometry? value) => element.SetValue(IconProperty, value);

    public static string GetPlaceholder(DependencyObject element) => (string)element.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(DependencyObject element, string value) => element.SetValue(PlaceholderProperty, value);
}
