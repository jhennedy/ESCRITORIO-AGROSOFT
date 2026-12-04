using System.Net;
using System.Text.Json;
using Agrosoft.Core.Production;
using Agrosoft.Infrastructure.Production;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Production;

/// <summary>Cosechas contra produccion/lote-produccion y catalogos/productos_agro.</summary>
public class ApiCosechasServiceTests
{
    private const string Lote12 = """
        {"id":12,"productoAgroId":8,"cultivoId":2,"loteId":10,"subLoteId":20,"calidad":"excelente","fechaCosecha":"2026-11-01",
         "responsable":"Laura Gómez","observaciones":"Seco","cantidadKg":"120.00","stockDisponibleKg":"85.00","costoTotal":"36000.00"}
        """;

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("GET lotes-produccion", HttpStatusCode.OK, $"[{Lote12}]")
        .Responder("GET productos_agro", HttpStatusCode.OK, """[{"id":8,"nombre":"Fríjol cargamanto","unidadBase":"kg"}]""")
        .Responder("GET cultivos", HttpStatusCode.OK, """[{"id":2,"nombreCultivo":"Fríjol","loteId":10,"estado":"activo"}]""")
        .Responder("GET lotes", HttpStatusCode.OK, """[{"id":10,"nombre":"Lote 1","unidad_productiva_id":3}]""")
        .Responder("GET unidades-productivas", HttpStatusCode.OK, """[{"id":3,"nombre":"Pancoger","estado":"activa"}]""")
        .Responder("POST lotes-produccion", HttpStatusCode.Created, Lote12.Replace("\"id\":12", "\"id\":13"))
        .Responder("PATCH lotes-produccion/12", HttpStatusCode.OK, Lote12)
        .Responder("POST productos_agro", HttpStatusCode.Created, """{"id":9,"nombre":"Fríjol rojo","unidadBase":"kg"}""")
        .Responder("DELETE lotes-produccion/12", HttpStatusCode.OK);

    private static ApiCosechasService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    private static Cosecha Nueva(string cultivo = "Fríjol", double cantidad = 50, string medida = "kg") => new(
        string.Empty, "3", "Pancoger", cultivo, cantidad, medida, new DateOnly(2026, 11, 2), "Laura Gómez", CalidadCosecha.Buena, "",
        "10", "20", "2");

    [Fact]
    public async Task Mapea_la_cosecha_con_producto_unidad_y_ubicacion()
    {
        var c = Assert.Single(await Servicio(ApiBase()).ObtenerCosechasAsync());

        Assert.Equal(("12", "3", "Pancoger", "Fríjol cargamanto", 120d, "kg"), (c.Id, c.UnidadId, c.Unidad, c.Cultivo, c.Cantidad, c.UnidadMedida));
        Assert.Equal((CalidadCosecha.Excelente, "Laura Gómez", "Seco"), (c.Calidad, c.Responsable, c.Observaciones));
        Assert.Equal(("10", "20", "2", new DateOnly(2026, 11, 1)), (c.LoteId, c.SubloteId, c.CultivoId, c.Fecha));
    }

    [Fact]
    public async Task Con_el_nombre_del_cultivo_el_backend_elige_el_producto()
    {
        var api = ApiBase();
        var guardada = await Servicio(api).GuardarCosechaAsync(Nueva());

        var cuerpo = Cuerpo(api, "POST", "lotes-produccion");
        Assert.Equal((2, 50d, "buena", "2026-11-02"),
            (cuerpo.GetProperty("cultivoId").GetInt32(), cuerpo.GetProperty("cantidadKg").GetDouble(),
             cuerpo.GetProperty("calidad").GetString(), cuerpo.GetProperty("fechaCosecha").GetString()));
        Assert.False(cuerpo.TryGetProperty("productoAgroId", out _));
        Assert.False(cuerpo.TryGetProperty("observaciones", out _));
        Assert.Equal("13", guardada.Id);
    }

    [Fact]
    public async Task Usa_el_producto_existente_o_lo_crea()
    {
        var api = ApiBase();
        var servicio = Servicio(api);

        await servicio.GuardarCosechaAsync(Nueva("fríjol cargamanto"));
        Assert.Equal(8, Cuerpo(api, "POST", "lotes-produccion").GetProperty("productoAgroId").GetInt32());

        await servicio.GuardarCosechaAsync(Nueva("Fríjol rojo"));
        Assert.Equal("kg", Cuerpo(api, "POST", "productos_agro").GetProperty("unidadBase").GetString());
        Assert.Equal(9, Cuerpo(api, "POST", "lotes-produccion").GetProperty("productoAgroId").GetInt32());
    }

    [Fact]
    public async Task Las_toneladas_se_guardan_en_kg_y_se_siguen_viendo_en_toneladas()
    {
        var enToneladas = Lote12.Replace("\"cantidadKg\"", "\"unidadMedida\":\"toneladas\",\"cantidadKg\"");
        var api = ApiBase()
            .Responder("POST lotes-produccion", HttpStatusCode.Created, enToneladas)
            .Responder("GET lotes-produccion", HttpStatusCode.OK, $"[{enToneladas}]");

        await Servicio(api).GuardarCosechaAsync(Nueva(cantidad: 0.12, medida: "toneladas"));

        var cuerpo = Cuerpo(api, "POST", "lotes-produccion");
        Assert.Equal((120d, "toneladas"), (cuerpo.GetProperty("cantidadKg").GetDouble(), cuerpo.GetProperty("unidadMedida").GetString()));

        // Un servicio nuevo (la app reabierta) sigue viéndola en toneladas: la unidad viene del servidor.
        var c = Assert.Single(await Servicio(api).ObtenerCosechasAsync());
        Assert.Equal((0.12, "toneladas"), (c.Cantidad, c.UnidadMedida));
    }

    [Fact]
    public async Task Las_cajas_se_guardan_en_el_servidor_con_su_unidad()
    {
        var enCajas = Lote12.Replace("\"id\":12", "\"id\":14").Replace("\"cantidadKg\":\"120.00\"", "\"unidadMedida\":\"cajas\",\"cantidadKg\":\"30\"");
        var api = ApiBase()
            .Responder("POST lotes-produccion", HttpStatusCode.Created, enCajas)
            .Responder("GET lotes-produccion", HttpStatusCode.OK, $"[{enCajas}]")
            .Responder("DELETE lotes-produccion/14", HttpStatusCode.OK);

        var guardada = await Servicio(api).GuardarCosechaAsync(Nueva(cantidad: 30, medida: "cajas"));

        // Sin conversión: cantidadKg lleva las 30 cajas y la unidad viaja aparte.
        var cuerpo = Cuerpo(api, "POST", "lotes-produccion");
        Assert.Equal((30d, "cajas"), (cuerpo.GetProperty("cantidadKg").GetDouble(), cuerpo.GetProperty("unidadMedida").GetString()));
        Assert.Equal("14", guardada.Id);

        var c = Assert.Single(await Servicio(api).ObtenerCosechasAsync());
        Assert.Equal(("14", 30d, "cajas"), (c.Id, c.Cantidad, c.UnidadMedida));

        await Servicio(api).EliminarCosechaAsync("14");
        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Delete && s.Ruta == "lotes-produccion/14");
    }

    [Fact]
    public async Task Las_cosechas_sin_unidad_guardada_son_kg()
    {
        var c = Assert.Single(await Servicio(ApiBase()).ObtenerCosechasAsync());

        Assert.Equal((120d, "kg"), (c.Cantidad, c.UnidadMedida));
    }

    [Fact]
    public async Task Edita_con_patch_y_elimina_con_delete()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var c = Assert.Single(await servicio.ObtenerCosechasAsync());

        await servicio.GuardarCosechaAsync(c with { Cantidad = 110, Calidad = CalidadCosecha.Regular, Observaciones = "" });
        var cuerpo = Cuerpo(api, "PATCH", "lotes-produccion/12");
        Assert.Equal((110d, "kg", "regular", ""),
            (cuerpo.GetProperty("cantidadKg").GetDouble(), cuerpo.GetProperty("unidadMedida").GetString(),
             cuerpo.GetProperty("calidad").GetString(), cuerpo.GetProperty("observaciones").GetString()));
        Assert.False(cuerpo.TryGetProperty("cultivoId", out _));

        await servicio.EliminarCosechaAsync("12");
        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Delete && s.Ruta == "lotes-produccion/12");
    }
}
