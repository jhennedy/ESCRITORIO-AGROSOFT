using Agrosoft.Core.Assistant;
using Agrosoft.Infrastructure.Api;

namespace Agrosoft.Infrastructure.Assistant;

/// <summary>
/// Chat contra la API NestJS. Contrato propuesto (PENDIENTE en el backend, requiere autorización):
/// <c>POST /asistente/mensajes</c> con <c>{ "mensaje": "..." }</c> → <c>{ "respuesta": "..." }</c>.
/// El backend reenvía la pregunta al webhook de n8n (URL y secreto en su .env) junto con el usuario del token.
/// </summary>
public sealed class ApiAsistenteService(IApiClient api) : IAsistenteService
{
    internal const string Ruta = "asistente/mensajes";

    public async Task<string> EnviarAsync(string mensaje, CancellationToken cancellationToken = default)
    {
        var respuesta = await api.PostAsync<RespuestaAsistenteDto>(Ruta, new { mensaje }, cancellationToken);
        return string.IsNullOrWhiteSpace(respuesta.Respuesta)
            ? "El asistente no devolvió una respuesta. Intenta de nuevo."
            : respuesta.Respuesta.Trim();
    }

    private sealed record RespuestaAsistenteDto(string? Respuesta);
}
