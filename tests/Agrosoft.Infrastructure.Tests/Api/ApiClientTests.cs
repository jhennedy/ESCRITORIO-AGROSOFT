using System.Net;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Session;

namespace Agrosoft.Infrastructure.Tests.Api;

/// <summary>Cliente HTTP común: serialización, traducción de errores, sesión vencida, conexión y cancelación.</summary>
public class ApiClientTests
{
    private sealed record Dato(int Id, string Nombre, string? Opcional = null);

    private static SessionService SesionActiva()
    {
        var sesion = new SessionService();
        sesion.Iniciar(new SesionUsuario(
            new Usuario("1", "Carlos", "Mendoza", "admin@agrosoft.co", "", "", Rol.Administrador, EstadoUsuario.Activo),
            "token-prueba", null, EsSimulada: false));
        return sesion;
    }

    [Fact]
    public async Task Get_DeserializaCamelCase()
    {
        var api = new ApiFalsa().Responder("GET datos", HttpStatusCode.OK, """[{"id":1,"nombre":"Lote A"}]""");

        var datos = await api.Cliente(new SessionService()).GetAsync<List<Dato>>("datos");

        Assert.Equal([new Dato(1, "Lote A")], datos);
    }

    [Fact]
    public async Task Post_NoEnviaCamposNulos()
    {
        // El backend usa forbidNonWhitelisted / IsOptional: los nulos no deben viajar.
        var api = new ApiFalsa().Responder("POST datos", HttpStatusCode.Created, """{"id":2,"nombre":"x"}""");

        await api.Cliente(new SessionService()).PostAsync<Dato>("datos", new Dato(2, "x"));

        Assert.Equal("""{"id":2,"nombre":"x"}""", api.Solicitudes.Single().Cuerpo);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "No tienes permiso para realizar esta acción", "datos.sin_permiso", "No tienes permiso para realizar esta acción")]
    [InlineData(HttpStatusCode.Conflict, "Ya existe un usuario con ese correo", "datos.conflicto", "Ya existe un usuario con ese correo")]
    [InlineData(HttpStatusCode.BadRequest, "Debe quedar al menos un administrador activo", "datos.invalidos", "Debe quedar al menos un administrador activo")]
    [InlineData(HttpStatusCode.NotFound, "Usuario 9 no encontrado", "datos.no_encontrado", "Usuario 9 no encontrado")]
    [InlineData(HttpStatusCode.NotFound, "Cannot GET /reportes", "datos.funcion_no_disponible", null)]
    [InlineData(HttpStatusCode.InternalServerError, "Internal server error", "datos.error_servidor", null)]
    public void MapearError_UsaElMensajeDelBackendCuandoEsUtil(HttpStatusCode estado, string mensaje, string codigo, string? esperado)
    {
        var error = ApiClient.MapearError(estado, mensaje);

        Assert.Equal(codigo, error.Codigo);
        if (esperado is not null)
        {
            Assert.Equal(esperado, error.Mensaje);
        }
    }

    [Fact]
    public async Task ErrorDeValidacion_TomaElPrimerMensajeDeLaLista()
    {
        var api = new ApiFalsa().Responder("POST datos", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["correo must be an email","password too short"],"error":"Bad Request"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => api.Cliente(new SessionService()).PostAsync<Dato>("datos", new Dato(1, "x")));

        Assert.Equal("correo must be an email", ex.Message);
        Assert.False(ex.EsTransitorio);
    }

    [Fact]
    public async Task NoAutorizado_CierraLaSesionYPideIniciarDeNuevo()
    {
        var sesion = SesionActiva();
        var api = new ApiFalsa().Responder("GET datos", HttpStatusCode.Unauthorized, """{"statusCode":401,"message":"Unauthorized"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => api.Cliente(sesion).GetAsync<List<Dato>>("datos"));

        Assert.Equal(ErroresDatos.SesionVencida, ex.Error);
        Assert.False(sesion.EstaAutenticado);
    }

    [Fact]
    public async Task EnviaElTokenDeLaSesion()
    {
        var api = new ApiFalsa().Responder("GET datos", HttpStatusCode.OK, "[]");
        var cliente = new ApiClient(new FabricaConToken(api, SesionActiva()), SesionActiva(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ApiClient>.Instance);

        await cliente.GetAsync<List<Dato>>("datos");

        Assert.Equal("Bearer token-prueba", api.Solicitudes.Single().Autorizacion);
    }

    [Fact]
    public async Task SinConexion_MensajeComprensibleYReintentable()
    {
        var api = new ApiFalsa().Lanzar("GET datos", new HttpRequestException("No es posible conectar con el servidor remoto"));

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => api.Cliente(new SessionService()).GetAsync<List<Dato>>("datos"));

        Assert.Equal(ErroresDatos.SinConexion, ex.Error);
        Assert.True(ex.EsTransitorio);
    }

    [Fact]
    public async Task TiempoAgotado_SeDistingueDeLaCancelacion()
    {
        var api = new ApiFalsa().Lanzar("GET datos", new TaskCanceledException("timeout", new TimeoutException()));

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => api.Cliente(new SessionService()).GetAsync<List<Dato>>("datos"));

        Assert.Equal(ErroresDatos.TiempoAgotado, ex.Error);
    }

    [Fact]
    public async Task CancelacionDeQuienLlama_SePropaga()
    {
        var api = new ApiFalsa().Responder("GET datos", HttpStatusCode.OK, "[]");
        using var cancelacion = new CancellationTokenSource();
        await cancelacion.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.Cliente(new SessionService()).GetAsync<List<Dato>>("datos", cancelacion.Token));
    }

    [Fact]
    public async Task RespuestaNoJson_EsRespuestaInvalida()
    {
        var api = new ApiFalsa().Responder("GET datos", HttpStatusCode.OK, "<html>proxy</html>");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => api.Cliente(new SessionService()).GetAsync<List<Dato>>("datos"));

        Assert.Equal(ErroresDatos.RespuestaInvalida, ex.Error);
    }

    /// <summary>Encadena AuthHeaderHandler como lo hace el contenedor de dependencias.</summary>
    private sealed class FabricaConToken(HttpMessageHandler interno, ISessionService sesion) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new AuthHeaderHandler(sesion) { InnerHandler = interno }, disposeHandler: false) { BaseAddress = new Uri("http://api.prueba/") };
    }
}
