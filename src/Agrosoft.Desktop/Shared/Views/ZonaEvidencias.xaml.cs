using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Agrosoft.Desktop.Shared.Views;

/// <summary>Selector de fotografías de evidencia (input type="file" multiple del prototipo).</summary>
public partial class ZonaEvidencias : UserControl
{
    public static readonly DependencyProperty EvidenciasProperty = DependencyProperty.Register(
        nameof(Evidencias), typeof(int), typeof(ZonaEvidencias),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, AlCambiar));

    /// <summary>Rutas de las fotografías elegidas (para enviarlas al servidor). Se lee con OneWayToSource.</summary>
    public static readonly DependencyProperty ArchivosProperty = DependencyProperty.Register(
        nameof(Archivos), typeof(IReadOnlyList<string>), typeof(ZonaEvidencias), new FrameworkPropertyMetadata(Array.Empty<string>()));

    public ZonaEvidencias() => InitializeComponent();

    public IReadOnlyList<string> Archivos
    {
        get => (IReadOnlyList<string>)GetValue(ArchivosProperty);
        set => SetValue(ArchivosProperty, value);
    }

    /// <summary>Cantidad de fotografías adjuntadas.</summary>
    public int Evidencias
    {
        get => (int)GetValue(EvidenciasProperty);
        set => SetValue(EvidenciasProperty, value);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Elegir();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space)
        {
            Elegir();
            e.Handled = true;
        }
    }

    private static void AlCambiar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var zona = (ZonaEvidencias)d;
        var cantidad = (int)e.NewValue;
        zona.Texto.Text = cantidad > 0
            ? $"{cantidad} {(cantidad == 1 ? "fotografía adjuntada" : "fotografías adjuntadas")} · Cambiar"
            : "Cargar fotografías (JPG, PNG)";
    }

    private void Elegir()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Cargar fotografías",
            Filter = "Imágenes JPG o PNG|*.jpg;*.jpeg;*.png",
            Multiselect = true,
        };
        if (dialogo.ShowDialog() == true)
        {
            Archivos = dialogo.FileNames;
            Evidencias = dialogo.FileNames.Length;
        }
    }
}
