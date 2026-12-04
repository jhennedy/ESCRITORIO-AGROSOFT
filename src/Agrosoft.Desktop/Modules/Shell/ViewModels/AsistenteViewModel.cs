using System.Collections.ObjectModel;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>
/// Asistente virtual flotante (ChatAssistant.tsx del prototipo).
/// </summary>
/// <remarks>
/// SIMULADO, igual que en el prototipo: responde siempre con un texto fijo y no envía la conversación
/// a ningún servicio. La integración con un asistente real queda para una fase posterior.
/// </remarks>
public sealed partial class AsistenteViewModel : ViewModelBase
{
    public const string MensajeBienvenida =
        "Hola, soy el asistente de AGROSOFT. ¿En qué puedo ayudarte con la gestión agrícola?";

    public const string RespuestaSimulada =
        "He recibido tu consulta. Puedo orientarte sobre unidades productivas, incidencias, tratamientos y sensores.";

    public ObservableCollection<MensajeChat> Mensajes { get; } = [new(EsDelUsuario: false, MensajeBienvenida)];

    [ObservableProperty]
    public partial bool EstaAbierto { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EnviarCommand))]
    public partial string Borrador { get; set; } = string.Empty;

    [RelayCommand]
    private void Alternar() => EstaAbierto = !EstaAbierto;

    [RelayCommand]
    private void Cerrar() => EstaAbierto = false;

    private bool PuedeEnviar() => !string.IsNullOrWhiteSpace(Borrador);

    [RelayCommand(CanExecute = nameof(PuedeEnviar))]
    private void Enviar()
    {
        var texto = Borrador.Trim();
        if (texto.Length == 0)
        {
            return;
        }

        Mensajes.Add(new MensajeChat(EsDelUsuario: true, texto));
        Mensajes.Add(new MensajeChat(EsDelUsuario: false, RespuestaSimulada));
        Borrador = string.Empty;
    }
}

/// <summary>Mensaje de la conversación con el asistente.</summary>
public sealed record MensajeChat(bool EsDelUsuario, string Texto);
