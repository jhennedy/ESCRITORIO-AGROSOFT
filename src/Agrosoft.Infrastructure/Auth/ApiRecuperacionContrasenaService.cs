using Agrosoft.Core.Auth;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Recuperación real: POST auth/forgot-password { email } envía un correo con el enlace para la web (30 min) y un
/// código de 6 caracteres (10 min, 5 intentos); POST auth/reset-password-codigo { email, codigo, passwordNueva }
/// cambia la contraseña desde el escritorio. La web sigue usando su enlace sin cambios.
/// </summary>
/// <remarks>Contrato documentado en docs/api/autenticacion.md («Recuperación de contraseña»).</remarks>
public sealed class ApiRecuperacionContrasenaService(IApiClient api) : IRecuperacionContrasenaService
{
    public bool EsSimulado => false;

    public Task SolicitarEnlaceAsync(string correo, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Post, ApiEndpoints.AuthOlvideContrasena, new EmailRequestDto(Normalizar(correo)), cancellationToken);

    public Task RestablecerConCodigoAsync(string correo, string codigo, string contrasenaNueva, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Post, ApiEndpoints.AuthRestablecerConCodigo,
            new RestablecerConCodigoRequestDto(Normalizar(correo), codigo.Trim().ToUpperInvariant(), contrasenaNueva), cancellationToken);

    private static string Normalizar(string correo) => correo.Trim().ToLowerInvariant();
}
