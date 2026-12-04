using System.Windows;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>Propiedades adjuntas para los botones (WPF no las trae de serie).</summary>
public static class ButtonAssist
{
    /// <summary>Radio de las esquinas del botón.</summary>
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius", typeof(CornerRadius), typeof(ButtonAssist), new FrameworkPropertyMetadata(new CornerRadius(0)));

    /// <summary>
    /// Botón "plano" (clase .btn-flat del prototipo): no se eleva ni se aclara al pasar el puntero.
    /// Por defecto los botones siguen la regla global button:hover (elevación de 1 px y brillo 1.1).
    /// </summary>
    public static readonly DependencyProperty EsPlanoProperty = DependencyProperty.RegisterAttached(
        "EsPlano", typeof(bool), typeof(ButtonAssist), new FrameworkPropertyMetadata(false));

    public static CornerRadius GetCornerRadius(DependencyObject element) => (CornerRadius)element.GetValue(CornerRadiusProperty);

    public static void SetCornerRadius(DependencyObject element, CornerRadius value) => element.SetValue(CornerRadiusProperty, value);

    public static bool GetEsPlano(DependencyObject element) => (bool)element.GetValue(EsPlanoProperty);

    public static void SetEsPlano(DependencyObject element, bool value) => element.SetValue(EsPlanoProperty, value);
}
