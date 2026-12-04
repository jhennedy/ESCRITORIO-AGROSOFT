using System.Net;
using System.Text.Json;
using Agrosoft.Core.Finance;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Finance;

/// <summary>Finanzas contra comercial/transacciones_financieras y comercial/metas_produccion.</summary>
public class ApiFinanzasServiceTests
{
    private const string Transacciones = """
        [{"id":1,"fecha":"2026-11-09T21:42:00.000Z","tipo":"ingreso","categoria":"Venta de cosecha","descripcion":"Venta AGS-000005",
          "monto":238000,"origen":"venta","referencia":"AGS-000005","usuario":"Ana Pérez","actividadId":null,"insumoId":null,"ventaId":5},
         {"id":2,"fecha":"2026-11-10T15:00:00.000Z","tipo":"egreso","categoria":"Mantenimiento","descripcion":"",
          "monto":45000,"origen":"manual","referencia":null,"usuario":"Ana Pérez","actividadId":null,"insumoId":40,"ventaId":null}]
        """;

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("POST transacciones-financieras/generar", HttpStatusCode.Created, "{\"creadas\":0}")
        .Responder("GET transacciones-financieras", HttpStatusCode.OK, Transacciones)
        .Responder("POST transacciones-financieras", HttpStatusCode.Created, """{"id":3,"fecha":"2026-11-10T15:00:00.000Z","tipo":"egreso","categoria":"Transporte","descripcion":"Flete","monto":30000,"origen":"manual","usuario":"Ana Pérez","actividadId":92}""")
        .Responder("GET insumos", HttpStatusCode.OK, """[{"id":40,"nombre":"Urea"}]""")
        .Responder("GET actividades", HttpStatusCode.OK, """[{"id":92,"nombre":"Desyerbe manual"},{"id":5,"nombre":"Siembra"}]""")
        .Responder("GET ventas", HttpStatusCode.OK, """[{"id":5,"estado":"pagada","factura":{"numero":"000005","prefijo":"AGS"}},{"id":6,"estado":"anulada"}]""")
        .Responder("GET unidades-productivas", HttpStatusCode.OK, """[{"id":3,"nombre":"Pancoger"},{"id":4,"nombre":"Hortalizas"}]""")
        .Responder("GET metas-produccion", HttpStatusCode.OK, """
            [{"id":1,"unidadProductivaId":3,"anio":2026,"metaAnual":14500000,"esperadoFecha":91.7,
              "ventasMensuales":[{"mes":1,"ventas":0,"acumulado":0,"avance":0},{"mes":11,"ventas":238000,"acumulado":238000,"avance":1.6}]}]
            """)
        .Responder("POST metas-produccion", HttpStatusCode.Created, "{}");

    private static ApiFinanzasService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    [Fact]
    public async Task Genera_las_automaticas_y_las_lista_con_su_relacion()
    {
        var api = ApiBase();
        var lista = await Servicio(api).ObtenerTransaccionesAsync();

        Assert.Contains(api.Solicitudes, s => s.Ruta == "transacciones-financieras/generar");
        Assert.Equal(["2", "1"], lista.Select(t => t.Id)); // más reciente primero
        Assert.Equal((TipoTransaccion.Ingreso, "venta", "AGS-000005"), (lista[1].Tipo, lista[1].Origen, lista[1].Relacionado));
        Assert.Equal(("Urea", "Mantenimiento"), (lista[0].Relacionado, lista[0].Descripcion)); // sin descripción: la categoría
    }

    [Fact]
    public async Task Sin_permiso_para_generar_igual_lista()
    {
        var api = ApiBase().Responder("POST transacciones-financieras/generar", HttpStatusCode.Forbidden, """{"message":"No"}""");
        Assert.Equal(2, (await Servicio(api).ObtenerTransaccionesAsync()).Count);
    }

    [Theory]
    [InlineData("ACT-000092 · Desyerbe manual", "actividadId", 92)]
    [InlineData("AGS-000005", "ventaId", 5)]
    [InlineData("Urea", "insumoId", 40)]
    public async Task La_manual_se_relaciona_por_id(string relacionado, string campo, int id)
    {
        var api = ApiBase();
        var t = new TransaccionFinanciera(string.Empty, new DateTime(2026, 11, 10, 10, 0, 0), TipoTransaccion.Egreso, "Transporte", "Flete",
            30000, "manual", relacionado, "Ana");

        var guardada = await Servicio(api).RegistrarTransaccionAsync(t);

        var cuerpo = Cuerpo(api, "POST", "transacciones-financieras");
        Assert.Equal(id, cuerpo.GetProperty(campo).GetInt32());
        Assert.Equal(("egreso", "Transporte", 30000m), (cuerpo.GetProperty("tipo").GetString(), cuerpo.GetProperty("categoria").GetString(), cuerpo.GetProperty("monto").GetDecimal()));
        Assert.StartsWith("2026-11-10T10:00:00", cuerpo.GetProperty("fecha").GetString());
        Assert.Equal(relacionado, guardada.Relacionado);
    }

    [Fact]
    public async Task Metas_con_su_avance_y_definir_por_unidad()
    {
        var api = ApiBase();
        var servicio = Servicio(api);

        var meta = Assert.Single(await servicio.ObtenerMetasAsync());
        Assert.Equal(("Pancoger", 2026, 14500000m, 91.7), (meta.UnidadProductiva, meta.Anio, meta.MetaAnual, meta.EsperadoFecha));
        Assert.Equal(["Ene", "Nov"], meta.VentasMensuales.Select(v => v.Mes));

        await servicio.GuardarMetaAsync(new MetaProduccion("x", "hortalizas", 2027, 9000000, 0, []));
        var cuerpo = Cuerpo(api, "POST", "metas-produccion");
        Assert.Equal((4, 2027, 9000000m), (cuerpo.GetProperty("unidadProductivaId").GetInt32(), cuerpo.GetProperty("anio").GetInt32(), cuerpo.GetProperty("valorMeta").GetDecimal()));
    }

    [Fact]
    public async Task Las_listas_del_formulario_salen_del_servidor()
    {
        var o = await Servicio(ApiBase()).ObtenerOpcionesAsync();

        Assert.Equal(["Ninguna", "ACT-000092 · Desyerbe manual", "ACT-000005 · Siembra"], o.Actividades);
        Assert.Equal(["Ninguno", "Urea"], o.Insumos);
        Assert.Equal(["Ninguna", "AGS-000005"], o.Ventas); // sin anuladas
        Assert.Equal(["Pancoger", "Hortalizas"], o.Unidades);
    }
}
