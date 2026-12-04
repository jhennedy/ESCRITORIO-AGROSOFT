using System.Windows.Controls;
using System.Windows;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Permite enlazar <see cref="PasswordBox.Password"/> al ViewModel (MVVM) e indica si hay texto
/// para mostrar u ocultar el texto de ayuda. La contraseña solo vive en memoria.
/// </summary>
public static class PasswordBoxAssist
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(PasswordBoxAssist), new PropertyMetadata(false, OnEnabledChanged));

    public static readonly DependencyProperty PasswordProperty = DependencyProperty.RegisterAttached(
        "Password", typeof(string), typeof(PasswordBoxAssist),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPasswordChanged));

    public static readonly DependencyProperty HasPasswordProperty = DependencyProperty.RegisterAttached(
        "HasPassword", typeof(bool), typeof(PasswordBoxAssist), new PropertyMetadata(false));

    private static readonly DependencyProperty IsUpdatingProperty = DependencyProperty.RegisterAttached(
        "IsUpdating", typeof(bool), typeof(PasswordBoxAssist), new PropertyMetadata(false));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);

    public static string GetPassword(DependencyObject element) => (string)element.GetValue(PasswordProperty);

    public static void SetPassword(DependencyObject element, string value) => element.SetValue(PasswordProperty, value);

    public static bool GetHasPassword(DependencyObject element) => (bool)element.GetValue(HasPasswordProperty);

    public static void SetHasPassword(DependencyObject element, bool value) => element.SetValue(HasPasswordProperty, value);

    private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox caja)
        {
            return;
        }

        caja.PasswordChanged -= AlCambiarContrasena;
        if ((bool)e.NewValue)
        {
            caja.PasswordChanged += AlCambiarContrasena;
            SetHasPassword(caja, caja.Password.Length > 0);
        }
    }

    private static void OnPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox caja || (bool)caja.GetValue(IsUpdatingProperty))
        {
            return;
        }

        var nueva = e.NewValue as string ?? string.Empty;
        if (caja.Password != nueva)
        {
            caja.Password = nueva;
        }

        SetHasPassword(caja, nueva.Length > 0);
    }

    private static void AlCambiarContrasena(object sender, RoutedEventArgs e)
    {
        var caja = (PasswordBox)sender;
        caja.SetValue(IsUpdatingProperty, true);
        SetPassword(caja, caja.Password);
        caja.SetValue(IsUpdatingProperty, false);
        SetHasPassword(caja, caja.Password.Length > 0);
    }
}
