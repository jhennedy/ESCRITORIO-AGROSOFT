using System.Net;
using System.Text.Json;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Auth;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Auth;

/// <summary>Registro público contra el contrato real: auth/register, auth/verificar-correo y auth/reenviar-codigo.</summary>
public class ApiRegistroCuentasServiceTests
{
    private static readonly SolicitudRegistro Aprendiz = new(
        "Sofía", "Vargas", "Sofia@Agrosoft.co", "310 555 0182", "1075 000 111", "aprendiz",
        "Análisis y desarrollo de software", "2854791", "data:image/jpeg;base64,AAAA");

    private static IRegistroCuentasService Servicio(ApiFalsa api) => new ApiRegistroCuentasService(api.Cliente(new SessionService()));

    private static Dictionary<string, string> Campos(string? json)
    {
        using var documento = JsonDocument.Parse(json!);
        return documento.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
    }

    [Fact]
    public async Task SolicitarCodigo_EnviaCreateUsuarioDtoSinAutenticacion()
    {
        var api = new ApiFalsa().Responder("POST auth/register", HttpStatusCode.Created,
            """{"mensaje":"Te enviamos un código de 6 caracteres para verificar tu correo.","correo":"sofia@agrosoft.co"}""");
        var servicio = Servicio(api);

        Assert.False(servicio.EsSimulado);
        await servicio.SolicitarCodigoAsync(Aprendiz, "Agrosoft2026");

        var post = Assert.Single(api.Solicitudes);
        Assert.Null(post.Autorizacion);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["nombre"] = "Sofía", ["apellido"] = "Vargas", ["identificacion"] = "1075000111", ["correo"] = "sofia@agrosoft.co",
                ["password"] = "Agrosoft2026", ["telefono"] = "3105550182", ["rol"] = "APRENDIZ", ["programaFormacion"] = "ADSO",
                ["idFicha"] = "2854791", ["fotoPerfil"] = "data:image/jpeg;base64,AAAA",
            },
            Campos(post.Cuerpo));
    }

    [Fact]
    public async Task SolicitarCodigo_EncargadoTecnicoSinProgramaNiFoto_NoEnviaCamposVacios()
    {
        var api = new ApiFalsa().Responder("POST auth/register", HttpStatusCode.Created);
        var tecnico = Aprendiz with { Rol = "productor", ProgramaFormacion = null, IdFicha = null, Telefono = "", Foto = null };

        await Servicio(api).SolicitarCodigoAsync(tecnico, "Agrosoft2026");

        var campos = Campos(api.Solicitudes.Single().Cuerpo);
        Assert.Equal("ENCARGADO_TECNICO", campos["rol"]);
        Assert.DoesNotContain("programaFormacion", campos.Keys);
        Assert.DoesNotContain("idFicha", campos.Keys);
        Assert.DoesNotContain("telefono", campos.Keys);
        Assert.DoesNotContain("fotoPerfil", campos.Keys);
    }

    [Theory]
    [InlineData("", "aprendiz", "Agricultores", "123", "La identificación es obligatoria.")]
    [InlineData("1075", "aprendiz", null, "123", "El programa de formación es obligatorio para un Aprendiz.")]
    [InlineData("1075", "aprendiz", "Agricultores", null, "El ID de ficha es obligatorio para un Aprendiz.")]
    [InlineData("1075", "aprendiz", "Agricultores", "12a", "El ID de ficha debe ser un número entero.")]
    [InlineData("1075", "productor", "Medicina", null, "Selecciona un programa de formación de la lista.")]
    public async Task SolicitarCodigo_ValidaLoQueElBackendExigeSinLlamarlo(string identificacion, string rol, string? programa, string? ficha, string error)
    {
        var api = new ApiFalsa();
        var solicitud = Aprendiz with { Identificacion = identificacion, Rol = rol, ProgramaFormacion = programa, IdFicha = ficha };

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).SolicitarCodigoAsync(solicitud, "Agrosoft2026"));

        Assert.Equal(error, ex.Message);
        Assert.Empty(api.Solicitudes);
    }

    [Fact]
    public async Task SolicitarCodigo_SinCorreoEnviado_MuestraElMensajeDelServidor()
    {
        var api = new ApiFalsa().Responder("POST auth/register", HttpStatusCode.ServiceUnavailable,
            """{"statusCode":503,"message":"No pudimos enviar el correo de verificación. Revisa que el correo esté bien escrito e intenta reenviar el código en un momento."}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).SolicitarCodigoAsync(Aprendiz, "Agrosoft2026"));

        Assert.StartsWith("No pudimos enviar el correo de verificación.", ex.Message);
    }

    [Fact]
    public async Task VerificarCodigo_EnviaCorreoYCodigoEnMayusculas_YDevuelveElErrorDelServidor()
    {
        var api = new ApiFalsa().Responder("POST auth/verificar-correo", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":["Código incorrecto. Te quedan 4 intento(s)."],"error":"Bad Request"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).VerificarCodigoAsync(" Sofia@Agrosoft.co ", "ab3k9z"));

        Assert.Equal("Código incorrecto. Te quedan 4 intento(s).", ex.Message);
        Assert.Equal(new Dictionary<string, string> { ["correo"] = "sofia@agrosoft.co", ["codigo"] = "AB3K9Z" }, Campos(api.Solicitudes.Single().Cuerpo));
    }

    [Fact]
    public async Task ReenviarCodigo_AntesDe60Segundos_DevuelveElMensajeDel429()
    {
        var api = new ApiFalsa().Responder("POST auth/reenviar-codigo", HttpStatusCode.TooManyRequests,
            """{"statusCode":429,"message":["Espera 60 segundos antes de pedir otro código."]}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).ReenviarCodigoAsync("sofia@agrosoft.co"));

        Assert.Equal("Espera 60 segundos antes de pedir otro código.", ex.Message);
        Assert.Equal(new Dictionary<string, string> { ["correo"] = "sofia@agrosoft.co" }, Campos(api.Solicitudes.Single().Cuerpo));
    }
}
