using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Agrosoft.Desktop.Modules.Shell.ViewModels;

namespace Agrosoft.Desktop.Modules.Shell.Views;

/// <summary>
/// Asistente virtual flotante. La lógica está en AsistenteViewModel; aquí solo hay comportamiento de
/// presentación: desplazar la conversación al último mensaje.
/// </summary>
public partial class AsistenteView : UserControl
{
    private AsistenteViewModel? _asistente;

    public AsistenteView()
    {
        InitializeComponent();
        DataContextChanged += AlCambiarDataContext;
        Unloaded += (_, _) => Desuscribir();
    }

    private void AlCambiarDataContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        Desuscribir();
        _asistente = e.NewValue as AsistenteViewModel;
        if (_asistente is not null)
        {
            _asistente.Mensajes.CollectionChanged += AlCambiarMensajes;
        }
    }

    private void Desuscribir()
    {
        if (_asistente is not null)
        {
            _asistente.Mensajes.CollectionChanged -= AlCambiarMensajes;
            _asistente = null;
        }
    }

    private void AlCambiarMensajes(object? sender, NotifyCollectionChangedEventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, ConversacionAsistente.ScrollToEnd);
}
