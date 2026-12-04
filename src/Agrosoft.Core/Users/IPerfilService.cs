namespace Agrosoft.Core.Users;

/// <summary>
/// «Mi Perfil» del usuario de la sesión (Perfil.tsx): datos personales, correo, contraseña y foto.
/// Cada método lanza <see cref="Common.ServicioDatosException"/> con el mensaje del servidor si la API lo rechaza.
/// </summary>
public interface IPerfilService
{
    /// <summary>Guarda nombre, apellido y teléfono (cualquier usuario puede cambiarlos). Devuelve el usuario guardado.</summary>
    Task<Usuario> ActualizarDatosAsync(string nombre, string apellido, string telefono, CancellationToken cancellationToken = default);

    /// <summary>Cambia el correo. El servidor solo lo permite al administrador.</summary>
    Task<Usuario> CambiarCorreoAsync(string correo, CancellationToken cancellationToken = default);

    /// <summary>Cambia la contraseña del usuario de la sesión.</summary>
    Task CambiarContrasenaAsync(string contrasenaActual, string contrasenaNueva, CancellationToken cancellationToken = default);

    /// <summary>Guarda la foto (data URL JPEG/PNG en base64) o la quita con null.</summary>
    Task GuardarFotoAsync(string? fotoDataUrl, CancellationToken cancellationToken = default);
}
