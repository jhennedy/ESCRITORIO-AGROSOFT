using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Users;

/// <summary>
/// «Mi Perfil» SIMULADO, como el prototipo: espera 800 ms y actualiza solo la sesión en memoria.
/// No cambia ninguna contraseña real.
/// </summary>
public sealed class DemoPerfilService(ISessionService sesion) : IPerfilService
{
    /// <summary>Retardo del guardado del prototipo (800 ms). Las pruebas lo ponen en cero.</summary>
    public static TimeSpan Retardo { get; set; } = TimeSpan.FromMilliseconds(800);

    public async Task<Usuario> ActualizarDatosAsync(string nombre, string apellido, string telefono, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Retardo, cancellationToken);
        return Actualizar(u => u with { Nombre = nombre.Trim(), Apellido = apellido.Trim(), Telefono = telefono.Trim() });
    }

    public Task<Usuario> CambiarCorreoAsync(string correo, CancellationToken cancellationToken = default) =>
        Task.FromResult(Actualizar(u => u with { Correo = correo.Trim() }));

    public Task CambiarContrasenaAsync(string contrasenaActual, string contrasenaNueva, CancellationToken cancellationToken = default) =>
        Task.Delay(Retardo, cancellationToken);

    public Task GuardarFotoAsync(string? fotoDataUrl, CancellationToken cancellationToken = default)
    {
        Actualizar(u => u with { Foto = fotoDataUrl });
        return Task.CompletedTask;
    }

    private Usuario Actualizar(Func<Usuario, Usuario> cambio)
    {
        var usuario = cambio(sesion.SesionActual?.Usuario ?? throw new ServicioDatosException(ErroresDatos.SesionVencida));
        sesion.ActualizarUsuario(usuario);
        return usuario;
    }
}
