using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Campo de formulario del prototipo: etiqueta (con * rojo si es obligatorio), control, texto de ayuda
/// y mensaje de validación. Equivale a Field / RequiredLabel / Help / ValidationMessage de las páginas React.
/// </summary>
public class CampoFormulario : ContentControl
{
    public static readonly DependencyProperty EtiquetaProperty = DependencyProperty.Register(
        nameof(Etiqueta), typeof(string), typeof(CampoFormulario), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EsRequeridoProperty = DependencyProperty.Register(
        nameof(EsRequerido), typeof(bool), typeof(CampoFormulario), new PropertyMetadata(false));

    public static readonly DependencyProperty AyudaProperty = DependencyProperty.Register(
        nameof(Ayuda), typeof(string), typeof(CampoFormulario), new PropertyMetadata(null));

    public static readonly DependencyProperty ErrorProperty = DependencyProperty.Register(
        nameof(Error), typeof(string), typeof(CampoFormulario), new PropertyMetadata(null));

    public string Etiqueta
    {
        get => (string)GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    public bool EsRequerido
    {
        get => (bool)GetValue(EsRequeridoProperty);
        set => SetValue(EsRequeridoProperty, value);
    }

    public string? Ayuda
    {
        get => (string?)GetValue(AyudaProperty);
        set => SetValue(AyudaProperty, value);
    }

    /// <summary>Mensaje de validación; cuando tiene texto reemplaza a la ayuda y se muestra en rojo.</summary>
    public string? Error
    {
        get => (string?)GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }
}
