using Agrosoft.Core.Assistant;

namespace Agrosoft.Infrastructure.Assistant;

/// <summary>Respuesta SIMULADA del prototipo (ChatAssistant.tsx): siempre el mismo texto.</summary>
public sealed class DemoAsistenteService : IAsistenteService
{
    public const string RespuestaSimulada =
        "He recibido tu consulta. Puedo orientarte sobre unidades productivas, incidencias, tratamientos y sensores.";

    public Task<string> EnviarAsync(string mensaje, CancellationToken cancellationToken = default) =>
        Task.FromResult(RespuestaSimulada);
}
