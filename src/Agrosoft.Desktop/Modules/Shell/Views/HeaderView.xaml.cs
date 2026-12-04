using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows;

namespace Agrosoft.Desktop.Modules.Shell.Views;

/// <summary>Barra superior. El único código es de presentación: alinear el menú de usuario a la derecha.</summary>
public partial class HeaderView : UserControl
{
    // Margen que deja el contenido del Popup para dibujar su sombra (ver HeaderView.xaml).
    private const double MargenSombra = 12;

    public HeaderView()
    {
        InitializeComponent();
        MenuUsuario.CustomPopupPlacementCallback = AlinearMenuALaDerecha;
    }

    private static CustomPopupPlacement[] AlinearMenuALaDerecha(Size tamanoPopup, Size tamanoDestino, Point desplazamiento) =>
    [
        new CustomPopupPlacement(
            new Point(tamanoDestino.Width - tamanoPopup.Width + MargenSombra, tamanoDestino.Height + 4),
            PopupPrimaryAxis.Horizontal),
    ];
}
