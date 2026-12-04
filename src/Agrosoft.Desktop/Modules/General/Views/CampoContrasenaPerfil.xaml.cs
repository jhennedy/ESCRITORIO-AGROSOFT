using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Modules.General.Views;

/// <summary>Campo de contraseña de Mi Perfil con botón para mostrarla.</summary>
public partial class CampoContrasenaPerfil : UserControl
{
    public static readonly DependencyProperty EtiquetaProperty = DependencyProperty.Register(
        nameof(Etiqueta), typeof(string), typeof(CampoContrasenaPerfil), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ContrasenaProperty = DependencyProperty.Register(
        nameof(Contrasena), typeof(string), typeof(CampoContrasenaPerfil),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty ErrorProperty = DependencyProperty.Register(
        nameof(Error), typeof(string), typeof(CampoContrasenaPerfil), new PropertyMetadata(null, AlCambiarError));

    public CampoContrasenaPerfil() => InitializeComponent();

    public string Etiqueta
    {
        get => (string)GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    public string Contrasena
    {
        get => (string)GetValue(ContrasenaProperty);
        set => SetValue(ContrasenaProperty, value);
    }

    public string? Error
    {
        get => (string?)GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    /// <summary>has-error: borde rojo.</summary>
    private static void AlCambiarError(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var campo = (CampoContrasenaPerfil)d;
        campo.Caja.BorderBrush = string.IsNullOrEmpty(e.NewValue as string)
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD5, 0xD9, 0xCF))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26));
    }
}
