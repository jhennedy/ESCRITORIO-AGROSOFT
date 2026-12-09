namespace Agrosoft.Core.Assistant;

/// <summary>
/// Asistente virtual del chat flotante. En modo "Api" la pregunta va al backend NestJS
/// (<c>POST /asistente/mensajes</c>), que la reenvía al flujo de n8n donde está el bot.
/// </summary>
public interface IAsistenteService
{
    /// <summary>Envía la pregunta del usuario y devuelve la respuesta del bot.</summary>
    Task<string> EnviarAsync(string mensaje, CancellationToken cancellationToken = default);
}
