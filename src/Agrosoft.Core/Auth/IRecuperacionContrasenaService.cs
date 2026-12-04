namespace Agrosoft.Core.Auth;

/// <summary>
/// «¿Olvidaste tu contraseña?» de Login.tsx. Simulado: enlace de prueba dentro del escritorio. Real (API): el servidor
/// envía un correo con el enlace para la web y un código de 6 caracteres con el que se restablece aquí mismo.
/// </summary>
public interface IRecuperacionContrasenaService
{
    /// <summary>true: no se envía ningún correo y se usa el enlace de prueba del prototipo.</summary>
    bool EsSimulado { get; }

    /// <summary>
    /// Pide el enlace de recuperación. El servidor responde igual exista o no la cuenta (no revela qué correos están
    /// registrados). Lanza <see cref="Common.ServicioDatosException"/> si no se puede comunicar con el servidor.
    /// </summary>
    Task SolicitarEnlaceAsync(string correo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cambia la contraseña con el código del correo. Lanza <see cref="Common.ServicioDatosException"/> con el mensaje
    /// del servidor si el código es incorrecto, venció o se agotaron los intentos.
    /// </summary>
    Task RestablecerConCodigoAsync(string correo, string codigo, string contrasenaNueva, CancellationToken cancellationToken = default);
}
