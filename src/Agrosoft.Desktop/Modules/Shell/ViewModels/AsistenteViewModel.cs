using System.Collections.ObjectModel;
using Agrosoft.Core.Assistant;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>
/// Asistente virtual flotante (ChatAssistant.tsx del prototipo).
/// </summary>
/// <remarks>
/// La respuesta viene de <see cref="IAsistenteService"/>: en modo Simulado es el texto fijo del prototipo;
/// en modo Api es el bot de n8n a través del backend (<c>POST /asistente/mensajes</c>).
/// </remarks>
public sealed partial class AsistenteViewModel(IAsistenteService asistente) : ViewModelBase
{
    public const string MensajeBienvenida =
        "Hola, soy el asistente de AGROSOFT. ¿En qué puedo ayudarte con la gestión agrícola?";

    public const string MensajeEscribiendo = "Escribiendo…";

    public ObservableCollection<MensajeChat> Mensajes { get; } = [new(EsDelUsuario: false, MensajeBienvenida)];

    [ObservableProperty]
    public partial bool EstaAbierto { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EnviarCommand))]
    public partial string Borrador { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EnviarCommand))]
    public partial bool EstaEsperando { get; set; }

    [RelayCommand]
    private void Alternar() => EstaAbierto = !EstaAbierto;

    [RelayCommand]
    private void Cerrar() => EstaAbierto = false;

    private bool PuedeEnviar() => !EstaEsperando && !string.IsNullOrWhiteSpace(Borrador);

    [RelayCommand(CanExecute = nameof(PuedeEnviar))]
    private async Task EnviarAsync()
    {
        var texto = Borrador.Trim();
        if (texto.Length == 0)
        {
            return;
        }

        Mensajes.Add(new MensajeChat(EsDelUsuario: true, texto));
        Borrador = string.Empty;

        var escribiendo = new MensajeChat(EsDelUsuario: false, MensajeEscribiendo);
        Mensajes.Add(escribiendo);
        EstaEsperando = true;

        string respuesta;
        try
        {
            respuesta = await asistente.EnviarAsync(texto);
        }
        catch (ServicioDatosException ex)
        {
            respuesta = ex.Message;
        }
        catch (Exception)
        {
            respuesta = ErroresDatos.Desconocido.Mensaje;
        }
        finally
        {
            EstaEsperando = false;
        }

        var indice = Mensajes.IndexOf(escribiendo);
        var mensaje = new MensajeChat(EsDelUsuario: false, respuesta);
        if (indice >= 0)
        {
            Mensajes[indice] = mensaje;
        }
        else
        {
            Mensajes.Add(mensaje);
        }
    }
}

/// <summary>Mensaje de la conversación con el asistente.</summary>
public sealed record MensajeChat(bool EsDelUsuario, string Texto);
