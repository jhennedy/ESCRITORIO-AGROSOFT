using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Agrosoft.Desktop.Modules.General.ViewModels;

namespace Agrosoft.Desktop.Modules.General.Views;

/// <summary>Zona para elegir la foto con un clic o soltando un archivo sobre ella.</summary>
public partial class ZonaArrastreFoto : UserControl
{
    public ZonaArrastreFoto() => InitializeComponent();

    private CambiarFotoViewModel? Modelo => DataContext as CambiarFotoViewModel;

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Modelo?.SeleccionarCommand.Execute(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space)
        {
            Modelo?.SeleccionarCommand.Execute(null);
            e.Handled = true;
        }
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } archivos)
        {
            Modelo?.Cargar(archivos[0]);
        }
    }
}
