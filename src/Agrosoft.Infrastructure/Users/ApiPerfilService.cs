using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Users;

/// <summary>
/// «Mi Perfil» contra la API NestJS: PATCH /usuarios/:id con el id de la sesión y PATCH /usuarios/me/password.
/// El backend deja a cada usuario cambiar nombre, apellido, teléfono y foto; el correo solo al administrador.
/// Tras guardar se actualiza el usuario de la sesión para que el encabezado muestre los datos nuevos.
/// </summary>
/// <remarks>Contrato documentado en docs/api/usuarios.md («Mi Perfil»).</remarks>
public sealed class ApiPerfilService(IApiClient api, ISessionService sesion) : IPerfilService
{
    public Task<Usuario> ActualizarDatosAsync(string nombre, string apellido, string telefono, CancellationToken cancellationToken = default) =>
        GuardarAsync(new PerfilPropioRequestDto(nombre.Trim(), apellido.Trim(), telefono.Trim()), cancellationToken);

    public Task<Usuario> CambiarCorreoAsync(string correo, CancellationToken cancellationToken = default) =>
        GuardarAsync(new CambiarCorreoRequestDto(correo.Trim()), cancellationToken);

    public Task CambiarContrasenaAsync(string contrasenaActual, string contrasenaNueva, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Patch, ApiEndpoints.MiContrasena, new CambiarContrasenaRequestDto(contrasenaActual, contrasenaNueva), cancellationToken);

    public async Task GuardarFotoAsync(string? fotoDataUrl, CancellationToken cancellationToken = default)
    {
        var actual = UsuarioActual();
        object cuerpo = string.IsNullOrEmpty(fotoDataUrl) ? new QuitarFotoRequestDto() : new PerfilPropioRequestDto(FotoPerfil: fotoDataUrl);
        await api.EnviarAsync(HttpMethod.Patch, ApiEndpoints.Usuario(actual.Id), cuerpo, cancellationToken);
        if (sesion.SesionActual?.Usuario is { } usuario)
        {
            sesion.ActualizarUsuario(usuario with { Foto = string.IsNullOrEmpty(fotoDataUrl) ? null : fotoDataUrl });
        }
    }

    private async Task<Usuario> GuardarAsync(object cuerpo, CancellationToken cancellationToken)
    {
        var actual = UsuarioActual();
        var dto = await api.PatchAsync<UsuarioGestionDto>(ApiEndpoints.Usuario(actual.Id), cuerpo, cancellationToken);
        var guardado = ApiUsuariosService.MapearUsuario(dto)?.Usuario
                       ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);

        // La respuesta no trae la foto (pesa): se conserva la de la sesión.
        var usuario = (sesion.SesionActual?.Usuario ?? actual) with
        {
            Nombre = guardado.Nombre,
            Apellido = guardado.Apellido,
            Correo = guardado.Correo,
            Telefono = guardado.Telefono,
        };
        sesion.ActualizarUsuario(usuario);
        return usuario;
    }

    private Usuario UsuarioActual() =>
        sesion.SesionActual?.Usuario ?? throw new ServicioDatosException(ErroresDatos.SesionVencida);
}
