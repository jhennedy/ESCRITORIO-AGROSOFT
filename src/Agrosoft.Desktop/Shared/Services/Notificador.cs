using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>Aviso emergente verde de confirmación (toast del prototipo, arriba a la derecha).</summary>
public interface INotificador : INotifyPropertyChanged
{
    string? Mensaje { get; }

    void Mostrar(string mensaje);
}

/// <summary>Muestra el aviso durante 3 segundos, igual que showToast del prototipo.</summary>
public sealed partial class Notificador : ObservableObject, INotificador
{
    private CancellationTokenSource? _temporizador;

    [ObservableProperty]
    public partial string? Mensaje { get; private set; }

    public void Mostrar(string mensaje)
    {
        _temporizador?.Cancel();
        _temporizador?.Dispose();
        _temporizador = new CancellationTokenSource();
        Mensaje = mensaje;
        _ = OcultarAsync(_temporizador.Token);
    }

    private async Task OcultarAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), token);
            Mensaje = null;
        }
        catch (TaskCanceledException)
        {
            // Llegó otro aviso: se mantiene visible el nuevo.
        }
    }
}
