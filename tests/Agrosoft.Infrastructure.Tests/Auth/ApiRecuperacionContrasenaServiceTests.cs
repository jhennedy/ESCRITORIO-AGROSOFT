using System.Net;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Auth;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Auth;

/// <summary>«¿Olvidaste tu contraseña?» contra el contrato real: POST auth/forgot-password { email }.</summary>
public class ApiRecuperacionContrasenaServiceTests
{
    [Fact]
    public async Task SolicitarEnlace_EnviaSolicitarRecuperacionDtoSinAutenticacion()
    {
        var api = new ApiFalsa().Responder("POST auth/forgot-password", HttpStatusCode.OK,
            """{"mensaje":"Si el correo está registrado, recibirás un enlace de recuperación."}""");
        IRecuperacionContrasenaService servicio = new ApiRecuperacionContrasenaService(api.Cliente(new SessionService()));

        Assert.False(servicio.EsSimulado);
        await servicio.SolicitarEnlaceAsync(" Sofia@Agrosoft.co ");

        var post = Assert.Single(api.Solicitudes);
        Assert.Equal("""{"email":"sofia@agrosoft.co"}""", post.Cuerpo);
        Assert.Null(post.Autorizacion);
    }

    [Fact]
    public async Task RestablecerConCodigo_EnviaRestablecerConCodigoDto()
    {
        var api = new ApiFalsa().Responder("POST auth/reset-password-codigo", HttpStatusCode.OK,
            """{"mensaje":"Contraseña restablecida correctamente"}""");

        await new ApiRecuperacionContrasenaService(api.Cliente(new SessionService()))
            .RestablecerConCodigoAsync(" Sofia@Agrosoft.co ", "ab3k9z", "NuevaClave1");

        var post = Assert.Single(api.Solicitudes);
        Assert.Equal("""{"email":"sofia@agrosoft.co","codigo":"AB3K9Z","passwordNueva":"NuevaClave1"}""", post.Cuerpo);
        Assert.Null(post.Autorizacion);
    }

    [Fact]
    public async Task RestablecerConCodigo_CodigoIncorrecto_LanzaElMensajeDelServidor()
    {
        var api = new ApiFalsa().Responder("POST auth/reset-password-codigo", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["Código incorrecto. Te quedan 4 intento(s)."],"error":"Bad Request"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => new ApiRecuperacionContrasenaService(api.Cliente(new SessionService()))
            .RestablecerConCodigoAsync("sofia@agrosoft.co", "ZZZZZZ", "NuevaClave1"));

        Assert.Equal("Código incorrecto. Te quedan 4 intento(s).", ex.Message);
    }

    [Fact]
    public async Task SolicitarEnlace_SinConexion_LanzaElErrorDeConexion()
    {
        var api = new ApiFalsa().Lanzar("POST auth/forgot-password", new HttpRequestException("sin red"));

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiRecuperacionContrasenaService(api.Cliente(new SessionService())).SolicitarEnlaceAsync("sofia@agrosoft.co"));

        Assert.Equal(ErroresDatos.SinConexion.Mensaje, ex.Message);
    }
}
