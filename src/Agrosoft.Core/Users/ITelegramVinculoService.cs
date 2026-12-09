namespace Agrosoft.Core.Users;

/// <summary>
/// Vínculo de la cuenta con el bot de Telegram (avisos de riego y sensores, y preguntas sobre la finca).
/// No está en el prototipo de Figma: se agregó a «Mi Perfil» con autorización del equipo, porque el bot pide un
/// código para vincular la cuenta y la app era el único lugar sin línea de comandos para obtenerlo.
/// API: <c>GET/DELETE /telegram/mi-vinculo</c> y <c>POST /telegram/codigo</c> (JWT del usuario de la sesión).
/// </summary>
public interface ITelegramVinculoService
{
    /// <summary>Dice si la cuenta de la sesión ya tiene un Telegram vinculado.</summary>
    Task<EstadoTelegram> ConsultarAsync(CancellationToken cancellationToken = default);

    /// <summary>Genera un código de 6 dígitos que el usuario envía al bot con /start (vence en pocos minutos).</summary>
    Task<CodigoTelegram> GenerarCodigoAsync(CancellationToken cancellationToken = default);

    /// <summary>Quita el vínculo: el bot deja de responderle y de enviarle avisos.</summary>
    Task DesvincularAsync(CancellationToken cancellationToken = default);
}

/// <summary>Estado del vínculo; <paramref name="Usuario"/> es el @usuario de Telegram si lo tiene.</summary>
public sealed record EstadoTelegram(bool Vinculado, string? Usuario = null, DateTimeOffset? VinculadoEn = null);

/// <summary>Código para el bot; <paramref name="Enlace"/> abre el bot con el código ya escrito (si el servidor conoce el bot).</summary>
public sealed record CodigoTelegram(string Codigo, int Minutos, string? Enlace = null);
