using System.Net;
using System.Text.Json;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;
using Agrosoft.Infrastructure.Users;

namespace Agrosoft.Infrastructure.Tests.Users;

/// <summary>«Mi Perfil» contra el contrato real: PATCH /usuarios/:id (ActualizarUsuarioAdminDto) y PATCH /usuarios/me/password.</summary>
public class ApiPerfilServiceTests
{
    private const string Vista = """
        {"id":4,"nombre":"Andrea","apellido":"Prueba","correo":"aprendiz.prueba@example.com","telefono":"3001112233",
         "identificacion":"1145678901","estado":"activo","rol":"APRENDIZ","rolLabel":"Aprendiz","programaFormacion":"ADSO",
         "programaLabel":"Análisis y Desarrollo de Software","idFicha":3225999,"ultimoIngreso":null,"creadoEn":null}
        """;

    private static SessionService Sesion(Rol rol = Rol.Aprendiz, string? foto = "data:image/png;base64,AAAA")
    {
        var sesion = new SessionService();
        sesion.Iniciar(new SesionUsuario(
            new Usuario("4", "Aprendiz", "Prueba", "aprendiz.prueba@example.com", "1145678901", "", rol, EstadoUsuario.Activo, Foto: foto),
            "token", null, EsSimulada: false));
        return sesion;
    }

    private static Dictionary<string, string?> Campos(string? json)
    {
        using var documento = JsonDocument.Parse(json!);
        return documento.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ValueKind == JsonValueKind.Null ? null : p.Value.ToString());
    }

    [Fact]
    public async Task ActualizarDatos_EnviaSoloLosCamposPropiosYActualizaLaSesion()
    {
        var sesion = Sesion();
        var api = new ApiFalsa().Responder("PATCH usuarios/4", HttpStatusCode.OK, Vista);

        var usuario = await new ApiPerfilService(api.Cliente(sesion), sesion).ActualizarDatosAsync(" Andrea ", "Prueba", "3001112233");

        var patch = Assert.Single(api.Solicitudes);
        Assert.Equal(
            new Dictionary<string, string?> { ["nombre"] = "Andrea", ["apellido"] = "Prueba", ["telefono"] = "3001112233" },
            Campos(patch.Cuerpo));
        Assert.Equal(("Andrea", "3001112233"), (usuario.Nombre, usuario.Telefono));
        // La respuesta no trae la foto: se conserva la de la sesión.
        Assert.Equal(("Andrea", "data:image/png;base64,AAAA"), (sesion.SesionActual!.Usuario.Nombre, sesion.SesionActual.Usuario.Foto));
    }

    [Fact]
    public async Task CambiarCorreo_DeUnNoAdministrador_DevuelveElMensajeDelServidor()
    {
        var sesion = Sesion();
        var api = new ApiFalsa().Responder("PATCH usuarios/4", HttpStatusCode.Forbidden,
            """{"statusCode":403,"message":"Solo el administrador puede cambiar: correo","error":"Forbidden"}""");

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiPerfilService(api.Cliente(sesion), sesion).CambiarCorreoAsync("nuevo@example.com"));

        Assert.Contains("Solo el administrador puede cambiar", error.Message);
        Assert.Equal(new Dictionary<string, string?> { ["correo"] = "nuevo@example.com" }, Campos(api.Solicitudes.Single().Cuerpo));
        Assert.Equal("aprendiz.prueba@example.com", sesion.SesionActual!.Usuario.Correo);
    }

    [Fact]
    public async Task CambiarContrasena_EnviaCambiarPasswordDto()
    {
        var sesion = Sesion();
        var api = new ApiFalsa().Responder("PATCH usuarios/me/password", HttpStatusCode.OK,
            """{"mensaje":"Contraseña actualizada correctamente","passwordActualizadoAt":"2026-12-03T10:00:00.000Z"}""");

        await new ApiPerfilService(api.Cliente(sesion), sesion).CambiarContrasenaAsync("Actual2026", "Nueva2026");

        Assert.Equal(
            new Dictionary<string, string?> { ["passwordActual"] = "Actual2026", ["passwordNueva"] = "Nueva2026" },
            Campos(api.Solicitudes.Single().Cuerpo));
    }

    [Fact]
    public async Task CambiarContrasena_ActualIncorrecta_LanzaElMensajeDelServidor()
    {
        var sesion = Sesion();
        var api = new ApiFalsa().Responder("PATCH usuarios/me/password", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["La contraseña actual es incorrecta"],"error":"Bad Request"}""");

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiPerfilService(api.Cliente(sesion), sesion).CambiarContrasenaAsync("Mala", "Nueva2026"));

        Assert.Equal("La contraseña actual es incorrecta", error.Message);
        Assert.True(sesion.EstaAutenticado);
    }

    [Fact]
    public async Task GuardarYQuitarFoto_EnvianFotoPerfil()
    {
        var sesion = Sesion(foto: null);
        var api = new ApiFalsa().Responder("PATCH usuarios/4", HttpStatusCode.OK, Vista);
        var servicio = new ApiPerfilService(api.Cliente(sesion), sesion);

        await servicio.GuardarFotoAsync("data:image/jpeg;base64,BBBB");
        Assert.Equal(new Dictionary<string, string?> { ["fotoPerfil"] = "data:image/jpeg;base64,BBBB" }, Campos(api.Solicitudes[0].Cuerpo));
        Assert.Equal("data:image/jpeg;base64,BBBB", sesion.SesionActual!.Usuario.Foto);

        await servicio.GuardarFotoAsync(null);
        // null explícito: el backend borra la foto solo si el campo viene en el cuerpo.
        Assert.Equal(new Dictionary<string, string?> { ["fotoPerfil"] = null }, Campos(api.Solicitudes[1].Cuerpo));
        Assert.Null(sesion.SesionActual!.Usuario.Foto);
    }
}
