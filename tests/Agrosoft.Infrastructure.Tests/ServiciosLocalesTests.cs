using System.Net.Http.Headers;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Configuration;
using Agrosoft.Infrastructure.Preferences;
using Agrosoft.Infrastructure.Session;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Infrastructure.Tests;

public sealed class ServiciosLocalesTests : IDisposable
{
    private readonly string _directorio = Path.Combine(Path.GetTempPath(), "agrosoft-tests-" + Guid.NewGuid().ToString("N"));

    private static SesionUsuario CrearSesion(string? token = "tkn") =>
        new(new Usuario("1", "A", "B", "a@b.co", "", "", Rol.Aprendiz, EstadoUsuario.Activo), token, null, false);

    public void Dispose()
    {
        if (Directory.Exists(_directorio))
        {
            Directory.Delete(_directorio, recursive: true);
        }
    }

    [Fact]
    public void SessionService_NotificaAlIniciarYFinalizar()
    {
        var servicio = new SessionService();
        var cambios = 0;
        servicio.SesionCambiada += (_, _) => cambios++;

        servicio.Iniciar(CrearSesion());
        Assert.True(servicio.EstaAutenticado);

        servicio.Finalizar();
        servicio.Finalizar(); // Sin sesión no vuelve a notificar.

        Assert.False(servicio.EstaAutenticado);
        Assert.Equal(2, cambios);
    }

    [Fact]
    public void Preferencias_GuardanYEliminanElCorreoRecordado()
    {
        var ruta = Path.Combine(_directorio, "preferencias.json");
        var servicio = new JsonPreferenciasService(NullLogger<JsonPreferenciasService>.Instance, ruta);

        Assert.Null(servicio.ObtenerCorreoRecordado());

        servicio.GuardarCorreoRecordado("  admin@agrosoft.co ");
        Assert.Equal("admin@agrosoft.co", new JsonPreferenciasService(NullLogger<JsonPreferenciasService>.Instance, ruta).ObtenerCorreoRecordado());

        servicio.GuardarCorreoRecordado(null);
        Assert.Null(servicio.ObtenerCorreoRecordado());
    }

    [Fact]
    public void Preferencias_ArchivoDanado_UsaValoresPorDefecto()
    {
        Directory.CreateDirectory(_directorio);
        var ruta = Path.Combine(_directorio, "preferencias.json");
        File.WriteAllText(ruta, "{ esto no es json");

        var servicio = new JsonPreferenciasService(NullLogger<JsonPreferenciasService>.Instance, ruta);

        Assert.Null(servicio.ObtenerCorreoRecordado());
    }

    [Theory]
    [InlineData("http://localhost:3000", 15, true)]
    [InlineData("https://api.agrosoft.co/", 300, true)]
    [InlineData("ftp://localhost", 15, false)]
    [InlineData("localhost:3000", 15, false)]
    [InlineData("http://localhost:3000", 0, false)]
    [InlineData("http://localhost:3000", 301, false)]
    public void ApiOptions_Validacion(string url, int timeout, bool esperado) =>
        Assert.Equal(esperado, new ApiOptions { BaseUrl = url, TimeoutSeconds = timeout }.EsValida());

    [Fact]
    public void ApiOptions_UriBaseSiempreTerminaEnBarra() =>
        Assert.Equal("http://localhost:3000/", new ApiOptions { BaseUrl = " http://localhost:3000 " }.ObtenerUriBase().ToString());

    [Fact]
    public async Task AuthHeaderHandler_AgregaElTokenBearerDeLaSesion()
    {
        var sesion = new SessionService();
        sesion.Iniciar(CrearSesion("mi-token"));
        var destino = ManejadorFalso.ConJson(System.Net.HttpStatusCode.OK, "{}");
        using var cliente = new HttpClient(new AuthHeaderHandler(sesion) { InnerHandler = destino });

        await cliente.GetAsync(new Uri("http://api.prueba/usuarios"));

        Assert.Equal(new AuthenticationHeaderValue("Bearer", "mi-token"), destino.UltimaSolicitud?.Headers.Authorization);
    }

    [Fact]
    public async Task AuthHeaderHandler_SinSesion_NoAgregaEncabezado()
    {
        var destino = ManejadorFalso.ConJson(System.Net.HttpStatusCode.OK, "{}");
        using var cliente = new HttpClient(new AuthHeaderHandler(new SessionService()) { InnerHandler = destino });

        await cliente.GetAsync(new Uri("http://api.prueba/usuarios"));

        Assert.Null(destino.UltimaSolicitud?.Headers.Authorization);
    }
}
