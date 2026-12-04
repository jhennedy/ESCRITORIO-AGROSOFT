using Agrosoft.Core.Common;

namespace Agrosoft.Core.Auth;

/// <summary>
/// Abstracción de autenticación. Implementaciones: MockAuthService (solo desarrollo) y
/// ApiAuthService (API NestJS). Se elige por configuración; las vistas no dependen de ninguna.
/// </summary>
public interface IAuthService
{
    /// <summary>True cuando la implementación activa es la autenticación simulada de desarrollo.</summary>
    bool EsSimulado { get; }

    /// <summary>Valida las credenciales y, si son correctas, inicia la sesión en <see cref="ISessionService"/>.</summary>
    Task<Result<SesionUsuario>> IniciarSesionAsync(CredencialesLogin credenciales, CancellationToken cancellationToken = default);

    /// <summary>Cierra la sesión actual.</summary>
    Task CerrarSesionAsync(CancellationToken cancellationToken = default);
}
