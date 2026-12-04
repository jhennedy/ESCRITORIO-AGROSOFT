using System.Net;
using Agrosoft.Core.Common;
using Agrosoft.Core.Wiki;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;
using Agrosoft.Infrastructure.Wiki;

namespace Agrosoft.Infrastructure.Tests.Wiki;

/// <summary>Wiki: fichas propias (/epas) más el catálogo público de AgroVisión (/agrovision/catalogo, solo lectura).</summary>
public class ApiWikiServiceTests
{
    private const string Epas = """
        [{"id":4,"nombre":"Broca del café","tipoEpa":"plaga","descripcion":"Insecto","manejoYControl":"## Control","creadoPor":"Ana Pérez",
          "createdAt":"2026-12-01T15:00:00.000Z","tiposCultivo":[{"id":1,"nombre":"Café"}]}]
        """;

    private const string Catalogo = """
        {"total":3,"fichas":[
          {"id":"d5741c2b","clave":"Enfermedad_Roya","nombreComun":"Roya del Café","nombreCientifico":"Hemileia vastatrix",
           "sinonimos":["roya anaranjada"],"tipo":"enfermedad","cultivo":"cafe","descripcion":"Hongo de la hoja.",
           "sintomas":"Manchas amarillas.\r\n\r\nFuente: Cenicafé","organosAfectados":["hoja"],"hospederos":[],
           "fotoUrl":"https://agrovision.sbs/archivos/plagas/x.jpg","avalada":false,"medidasContencion":null,"protocoloQuimico":null,
           "modelo":{"clase":"Enfermedad_Roya","desdeVersion":"2.0.0"}},
          {"id":"7bf4dc8f","clave":"Deficiencia_Zinc","nombreComun":"Deficiencia de Zinc-Zn","tipo":"deficiencia","cultivo":"cafe",
           "descripcion":"Brotes pequeños.","sintomas":null,"organosAfectados":["hoja","brote"],"avalada":true,
           "medidasContencion":"Aplicar sulfato de zinc","protocoloQuimico":["Dosis 1","Dosis 2"]},
          {"id":"vacia","nombreComun":"","tipo":"plaga"}]}
        """;

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("GET epas", HttpStatusCode.OK, Epas)
        .Responder("GET agrovision/catalogo", HttpStatusCode.OK, Catalogo);

    private static ApiWikiService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    [Fact]
    public async Task Muestra_los_articulos_propios_y_las_fichas_de_AgroVision()
    {
        var lista = await Servicio(ApiBase()).ObtenerArticulosAsync();

        Assert.Equal(["4", "av-d5741c2b", "av-7bf4dc8f"], lista.Select(a => a.Id));
        Assert.False(lista[0].SoloLectura);

        var roya = lista[1];
        Assert.Equal(("Roya del Café", "Enfermedades", "Café", "Hongo de la hoja.", "AgroVisión · SENA", true),
            (roya.Titulo, roya.Categoria, roya.Cultivo, roya.Resumen, roya.Autor, roya.SoloLectura));
        Assert.Contains("## Síntomas\nManchas amarillas.\n\nFuente: Cenicafé", roya.Contenido.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("- Hoja", roya.Contenido, StringComparison.Ordinal);
        Assert.Contains("Hemileia vastatrix", roya.Contenido, StringComparison.Ordinal);
        Assert.Contains("aún no avalada", roya.Contenido, StringComparison.Ordinal);
        Assert.Equal("https://agrovision.sbs/archivos/plagas/x.jpg", roya.FotoUrl);
        Assert.Null(lista[0].FotoUrl);

        var zinc = lista[2];
        Assert.Equal("Fertilización", zinc.Categoria);
        Assert.Null(zinc.FotoUrl);
        Assert.Contains("## Medidas de contención", zinc.Contenido, StringComparison.Ordinal);
        Assert.Contains("- Dosis 2", zinc.Contenido, StringComparison.Ordinal);
        Assert.Contains("avalada por agrónomos", zinc.Contenido, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_AgroVision_no_responde_se_muestran_los_propios()
    {
        var api = ApiBase().Responder("GET agrovision/catalogo", HttpStatusCode.BadGateway, """{"statusCode":502,"message":"No se pudo conectar con AgroVision"}""");

        var lista = await Servicio(api).ObtenerArticulosAsync();

        Assert.Equal(["4"], lista.Select(a => a.Id));
    }

    [Fact]
    public async Task Las_fichas_de_AgroVision_no_se_guardan_ni_se_eliminan()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var roya = (await servicio.ObtenerArticulosAsync()).Single(a => a.Id == "av-d5741c2b");

        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.GuardarArticuloAsync(roya with { Titulo = "Otra" }));
        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.EliminarArticuloAsync(roya.Id));
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
    }
}
