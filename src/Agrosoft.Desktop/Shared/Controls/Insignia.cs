using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Insignia redondeada de estado (Badge del prototipo: padding 4×9, radio 999, texto en negrita).
/// Los colores llegan como texto hexadecimal desde el ViewModel (Fondo, Tinta) para no depender de WPF.
/// </summary>
public class Insignia : Control
{
    public static readonly DependencyProperty TextoProperty = DependencyProperty.Register(
        nameof(Texto), typeof(string), typeof(Insignia), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty FondoProperty = DependencyProperty.Register(
        nameof(Fondo), typeof(string), typeof(Insignia), new PropertyMetadata("#F1F5F9"));

    public static readonly DependencyProperty TintaProperty = DependencyProperty.Register(
        nameof(Tinta), typeof(string), typeof(Insignia), new PropertyMetadata("#64748B"));

    static Insignia()
    {
        FocusableProperty.OverrideMetadata(typeof(Insignia), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(Insignia), new FrameworkPropertyMetadata(false));
    }

    public string Texto
    {
        get => (string)GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    public string Fondo
    {
        get => (string)GetValue(FondoProperty);
        set => SetValue(FondoProperty, value);
    }

    public string Tinta
    {
        get => (string)GetValue(TintaProperty);
        set => SetValue(TintaProperty, value);
    }
}

/// <summary>Colores de una insignia (fondo y texto), tomados de los diccionarios ESTADO/STATUS del prototipo.</summary>
public sealed record EstiloInsignia(string Texto, string Fondo, string Tinta);
