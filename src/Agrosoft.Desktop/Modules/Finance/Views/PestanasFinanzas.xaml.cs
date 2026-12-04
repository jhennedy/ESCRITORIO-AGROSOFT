using System.Windows;
using System.Windows.Controls;

namespace Agrosoft.Desktop.Modules.Finance.Views;

/// <summary>Pestañas comunes de Finanzas, Registrar transacción y Metas. El DataContext expone IrACommand.</summary>
public partial class PestanasFinanzas : UserControl
{
    public static readonly DependencyProperty EsMetasProperty = DependencyProperty.Register(
        nameof(EsMetas), typeof(bool), typeof(PestanasFinanzas), new PropertyMetadata(false));

    public PestanasFinanzas() => InitializeComponent();

    public bool EsMetas
    {
        get => (bool)GetValue(EsMetasProperty);
        set => SetValue(EsMetasProperty, value);
    }
}
