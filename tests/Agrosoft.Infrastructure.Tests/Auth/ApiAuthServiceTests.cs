using System.Net;
using System.Text;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Auth;
using Agrosoft.Infrastructure.Session;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Infrastructure.Tests.Auth;

public class ApiAuthServiceTests
{
    // JWT de prueba con payload {"id":"7","email":"admin@agrosoft.co","exp":1893456000} (sin firma válida).
    private const string TokenPrueba =
        "eyJhbGciOiJIUzI1NiJ9.eyJpZCI6IjciLCJlbWFpbCI6ImFkbWluQGFncm9zb2Z0LmNvIiwiZXhwIjoxODkzNDU2MDAwfQ.firma";

    private static readonly CredencialesLogin Credenciales = new("admin@agrosoft.co", "clave");

    private readonly SessionService _sesion = new();

    private ApiAuthService CrearServicio(ManejadorFalso manejador) =>
        new(new FabricaClientesFalsa(manejador), _sesion, NullLogger<ApiAuthService>.Instance);

    [Fact]
    public async Task LoginExitoso_IniciaSesionConLosDatosDelBackend()
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.Created, $$"""
            {
              "token": "{{TokenPrueba}}",
              "usuario": {
                "id": 7, "nombre": "Carlos", "apellido": "Mendoza", "correo": "Admin@Agrosoft.co",
                "telefono": "3101234567", "identificacion": "1023456789", "estado": "activo",
                "rol": "ADMINISTRADOR", "rolLabel": "Administrador", "fotoPerfil": null
              }
            }
            """);

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.True(resultado.EsExitoso);
        var sesion = Assert.IsType<SesionUsuario>(resultado.Valor);
        Assert.Equal("7", sesion.Usuario.Id);
        Assert.Equal("admin@agrosoft.co", sesion.Usuario.Correo);
        Assert.Equal(Rol.Administrador, sesion.Usuario.Rol);
        Assert.Equal(TokenPrueba, sesion.TokenAcceso);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1893456000), sesion.ExpiraEn);
        Assert.False(sesion.EsSimulada);
        Assert.Same(sesion, _sesion.SesionActual);
    }

    [Fact]
    public async Task Login_EnviaCorreoYContrasenaAlEndpointCorrecto()
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.Unauthorized, """{"message":"Credenciales inválidas"}""");

        await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Equal(HttpMethod.Post, manejador.UltimaSolicitud?.Method);
        Assert.Equal("http://api.prueba/auth/login", manejador.UltimaSolicitud?.RequestUri?.ToString());
        Assert.Equal("""{"email":"admin@agrosoft.co","password":"clave"}""", manejador.UltimoCuerpo);
    }

    [Theory]
    [InlineData("Credenciales inválidas", "auth.credenciales_invalidas")]
    [InlineData("Debes verificar tu correo con el código que te enviamos antes de iniciar sesión.", "auth.correo_no_verificado")]
    [InlineData("Tu cuenta está inactiva. Contacta al administrador.", "auth.cuenta_inactiva")]
    [InlineData("Tu cuenta está pendiente de aprobación. Un administrador debe activarla antes de que puedas iniciar sesión.", "auth.pendiente_aprobacion")]
    public async Task Error401_SeDistinguePorElMensajeDelBackend(string mensaje, string codigoEsperado)
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.Unauthorized,
            $$"""{"statusCode":401,"message":"{{mensaje}}","error":"Unauthorized"}""");

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Equal(codigoEsperado, resultado.Error?.Codigo);
        Assert.False(_sesion.EstaAutenticado);
    }

    [Fact]
    public async Task Error400DeValidacion_ConListaDeMensajes_EsCredencialesInvalidas()
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["El correo electrónico no es válido"],"error":"Bad Request"}""");

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.CredencialesInvalidas, resultado.Error);
    }

    [Fact]
    public async Task ErrorConCuerpoNoJson_SeMapeaPorCodigoHttp()
    {
        var manejador = new ManejadorFalso(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("<html>Bad gateway</html>", Encoding.UTF8, "text/html"),
        });

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.ErrorServidor, resultado.Error);
    }

    [Fact]
    public async Task UsuarioSinRol_DevuelveRolNoAsignado()
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.Created, $$$"""
            {"token":"{{{TokenPrueba}}}","usuario":{"id":7,"correo":"a@b.co","estado":"activo","rol":null}}
            """);

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.RolNoAsignado, resultado.Error);
        Assert.False(_sesion.EstaAutenticado);
    }

    [Fact]
    public async Task UsuarioInactivo_NoIniciaSesion()
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.Created, $$$"""
            {"token":"{{{TokenPrueba}}}","usuario":{"id":7,"correo":"a@b.co","estado":"pendiente","rol":"APRENDIZ"}}
            """);

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.CuentaInactiva, resultado.Error);
        Assert.False(_sesion.EstaAutenticado);
    }

    [Theory]
    [InlineData("""{"usuario":{"id":7,"correo":"a@b.co","rol":"APRENDIZ"}}""")]
    [InlineData("""{"token":"abc"}""")]
    [InlineData("""{"accessToken":"abc","user":{"id":7,"email":"a@b.co","rol":"APRENDIZ"}}""")]
    [InlineData("no es json")]
    public async Task RespuestaIncompleta_DevuelveRespuestaInvalida(string cuerpo)
    {
        var manejador = ManejadorFalso.ConJson(HttpStatusCode.OK, cuerpo);

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.RespuestaInvalida, resultado.Error);
    }

    [Fact]
    public async Task ServidorApagado_DevuelveServidorNoDisponible()
    {
        var manejador = new ManejadorFalso(_ => throw new HttpRequestException("Conexión rechazada"));

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.ServidorNoDisponible, resultado.Error);
    }

    [Fact]
    public async Task TiempoAgotado_DevuelveTiempoAgotado()
    {
        var manejador = new ManejadorFalso(_ => throw new TaskCanceledException("Timeout"));

        var resultado = await CrearServicio(manejador).IniciarSesionAsync(Credenciales);

        Assert.Same(ErroresAutenticacion.TiempoAgotado, resultado.Error);
    }

    [Fact]
    public async Task CancelacionDelUsuario_SePropaga()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var manejador = new ManejadorFalso(_ => throw new TaskCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CrearServicio(manejador).IniciarSesionAsync(Credenciales, cts.Token));
    }

    [Fact]
    public async Task CerrarSesion_FinalizaLaSesion()
    {
        _sesion.Iniciar(new SesionUsuario(
            new Usuario("1", "A", "B", "a@b.co", "", "", Rol.Aprendiz, EstadoUsuario.Activo), "t", null, false));

        await CrearServicio(ManejadorFalso.ConJson(HttpStatusCode.OK, "{}")).CerrarSesionAsync();

        Assert.False(_sesion.EstaAutenticado);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "auth.endpoint_no_disponible")]
    [InlineData(HttpStatusCode.Forbidden, "auth.cuenta_inactiva")]
    [InlineData(HttpStatusCode.GatewayTimeout, "auth.tiempo_agotado")]
    [InlineData(HttpStatusCode.InternalServerError, "auth.error_servidor")]
    [InlineData(HttpStatusCode.Conflict, "auth.desconocido")]
    public void MapearEstadoHttp_TraduceCodigos(HttpStatusCode estado, string codigo) =>
        Assert.Equal(codigo, ApiAuthService.MapearEstadoHttp(estado).Codigo);

    [Theory]
    [InlineData("sin.puntos")]
    [InlineData("a.%%%.c")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJpZCI6IjcifQ.firma")]
    public void LeerExpiracionJwt_TokenSinExpValida_DevuelveNull(string token) =>
        Assert.Null(ApiAuthService.LeerExpiracionJwt(token));

    private sealed class FabricaClientesFalsa(HttpMessageHandler manejador) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal(ApiEndpoints.NombreCliente, name);
            return new HttpClient(manejador, disposeHandler: false) { BaseAddress = new Uri("http://api.prueba/") };
        }
    }
}
