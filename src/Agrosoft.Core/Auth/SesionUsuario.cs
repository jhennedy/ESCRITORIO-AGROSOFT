using Agrosoft.Core.Users;
namespace Agrosoft.Core.Auth;

/// <summary>
/// Sesión activa en la aplicación. El token solo se mantiene en memoria.
/// </summary>
/// <param name="Usuario">Usuario autenticado.</param>
/// <param name="TokenAcceso">Token JWT emitido por la API (null en modo simulado).</param>
/// <param name="ExpiraEn">Fecha de expiración del token, si la API la informa.</param>
/// <param name="EsSimulada">Indica que la sesión proviene de la autenticación simulada de desarrollo.</param>
public sealed record SesionUsuario(
    Usuario Usuario,
    string? TokenAcceso,
    DateTimeOffset? ExpiraEn,
    bool EsSimulada)
{
    /// <summary>Evita que el token aparezca en registros o en el depurador.</summary>
    public override string ToString() =>
        $"SesionUsuario {{ Usuario = {Usuario.Correo}, Rol = {Usuario.Rol}, EsSimulada = {EsSimulada} }}";
}
