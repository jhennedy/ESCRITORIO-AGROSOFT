using System.Net;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Phytosanitary;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Phytosanitary;

/// <summary>Control fitosanitario contra el contrato real de NestJS (produccion/control_fitosanitario).</summary>
public class ApiFitosanitarioServiceTests
{
    private const string Contingencia7 = """
        {"id":7,"nombre":"Áfidos","tipo":"Plaga","epa":null,"cultivoId":2,"cultivo":"Fríjol","loteId":2,"lote":"Lote 1",
         "subLoteId":1,"sublote":"Sublote 1A","unidadProductivaId":3,"unidad":"Pancoger","zona":null,"fecha":"2026-08-05",
         "gravedad":"alta","estado":"en_seguimiento","descripcion":"Colonia en el envés","totalEvidencias":2,"registradoPor":"Ana Pérez"}
        """;

    private const string Tratamiento4 = """
        {"id":4,"nombre":"Imidacloprid","tipo":"Insecticida","cultivoId":2,"cultivo":"Fríjol","loteId":2,"lote":"Lote 1",
         "subLoteId":null,"sublote":null,"unidad":"Pancoger","fechaAplicacion":"2026-08-06","responsable":"Tomás Rojas",
         "producto":"Imidacloprid 70%","dosis":"150 ml/100L","metodoAplicacion":"Aplicación dirigida","contingenciaId":7,
         "contingencia":"Áfidos","estado":"en_ejecucion","aprobacion":"pendiente","aprobadoPor":null,"fechaAprobacion":null,
         "registradoPorId":3,"autoAprobado":false,"observaciones":"","costo":86400}
        """;

    private static ApiFalsa ApiBase(string aprobacion = "pendiente") => new ApiFalsa()
        .Responder("GET contingencias", HttpStatusCode.OK, $"[{Contingencia7}]")
        .Responder("POST contingencias", HttpStatusCode.Created, Contingencia7)
        .Responder("PATCH contingencias/7", HttpStatusCode.OK, Contingencia7)
        .Responder("DELETE contingencias/7", HttpStatusCode.OK)
        .Responder("GET epas", HttpStatusCode.OK, """[{"id":5,"nombre":"áfidos"},{"id":6,"nombre":"Trips"}]""")
        .Responder("GET usuarios", HttpStatusCode.OK, """
            [{"id":1,"nombre":"Ana","apellido":"Pérez","estado":"activo"},{"id":9,"nombre":"Inactivo","apellido":"X","estado":"inactivo"}]
            """)
        .Responder("GET tratamientos-fitosanitarios", HttpStatusCode.OK, $"[{Tratamiento4}]")
        .Responder("GET tratamientos-fitosanitarios/4", HttpStatusCode.OK, Tratamiento4.Replace("\"pendiente\"", $"\"{aprobacion}\""))
        .Responder("POST tratamientos-fitosanitarios", HttpStatusCode.Created, Tratamiento4)
        .Responder("PATCH tratamientos-fitosanitarios/4", HttpStatusCode.OK, Tratamiento4)
        .Responder("POST tratamientos-fitosanitarios/4/aprobacion", HttpStatusCode.Created, Tratamiento4.Replace("\"pendiente\"", "\"aprobado\""));

    private static ApiFitosanitarioService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    private static Contingencia NuevaContingencia(IReadOnlyList<string>? fotos = null) => new(
        string.Empty, "Áfidos", "3", "Pancoger", "Plaga", "Lote 1 · Sublote 1A", new DateOnly(2026, 8, 5), " Colonia ",
        GravedadContingencia.Critica, EstadoContingencia.Activa, "Ana Pérez", fotos?.Count ?? 0, "2", "1", "2", fotos);

    private static Tratamiento NuevoTratamiento(string origen = "Áfidos") => new(
        string.Empty, "Imidacloprid", "Insecticida", "Fríjol", "Pancoger", "Lote 1", "Sublote 1A", new DateOnly(2026, 8, 6), "Tomás Rojas",
        "Imidacloprid 70%", "150 ml/100L", "Aplicación dirigida", origen, EstadoTratamiento.Programado, AprobacionTratamiento.Pendiente,
        86400, string.Empty, Rol.Tecnico, "3", CultivoId: "2");

    [Fact]
    public async Task Mapea_las_contingencias_del_servidor()
    {
        var c = Assert.Single(await Servicio(ApiBase()).ObtenerContingenciasAsync());

        Assert.Equal(("7", "Áfidos", "3", "Pancoger", "Plaga"), (c.Id, c.Nombre, c.UnidadId, c.Unidad, c.Tipo));
        Assert.Equal("Lote 1 · Sublote 1A", c.Zona); // sin zona: lote y sublote
        Assert.Equal((GravedadContingencia.Alta, EstadoContingencia.EnSeguimiento), (c.Gravedad, c.Estado));
        Assert.Equal(("Ana Pérez", 2, "2", "1", "2"), (c.Responsable, c.Evidencias, c.LoteId, c.SubloteId, c.CultivoId));
        Assert.Equal(new DateOnly(2026, 8, 5), c.Fecha);
    }

    [Fact]
    public async Task Registra_la_contingencia_con_cultivo_epa_y_fotografias()
    {
        var foto = Path.Combine(Path.GetTempPath(), $"contingencia-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(foto, [1, 2, 3]);
        try
        {
            var api = ApiBase();
            await Servicio(api).GuardarContingenciaAsync(NuevaContingencia([foto]));

            var cuerpo = Cuerpo(api, "POST", "contingencias");
            Assert.Equal(2, cuerpo.GetProperty("cultivoId").GetInt32());
            Assert.Equal(5, cuerpo.GetProperty("epaId").GetInt32()); // sin distinguir mayúsculas
            Assert.False(cuerpo.TryGetProperty("loteId", out _)); // el backend lo toma del cultivo
            Assert.Equal(("critica", "activa", "Colonia", "2026-08-05"),
                (cuerpo.GetProperty("gravedad").GetString(), cuerpo.GetProperty("estado").GetString(),
                 cuerpo.GetProperty("descripcion").GetString(), cuerpo.GetProperty("fecha").GetString()));
            Assert.Equal("data:image/png;base64,AQID", cuerpo.GetProperty("evidencias")[0].GetString());
        }
        finally
        {
            File.Delete(foto);
        }
    }

    [Fact]
    public async Task Rechaza_una_fotografia_de_formato_no_admitido()
    {
        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            Servicio(ApiBase()).GuardarContingenciaAsync(NuevaContingencia(["foto.gif"])));
        Assert.Contains("JPG, PNG o WEBP", ex.Message);
    }

    [Fact]
    public async Task Edita_con_patch_y_conserva_en_memoria_el_responsable()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var original = Assert.Single(await servicio.ObtenerContingenciasAsync());

        var guardada = await servicio.GuardarContingenciaAsync(original with { Estado = EstadoContingencia.Resuelta, Responsable = "Laura Gómez" });

        var cuerpo = Cuerpo(api, "PATCH", "contingencias/7");
        Assert.Equal("resuelta", cuerpo.GetProperty("estado").GetString());
        Assert.False(cuerpo.TryGetProperty("responsable", out _));
        Assert.Equal("Laura Gómez", guardada.Responsable);
        Assert.Equal("Laura Gómez", Assert.Single(await servicio.ObtenerContingenciasAsync()).Responsable); // FI1
    }

    [Fact]
    public async Task Elimina_la_contingencia()
    {
        var api = ApiBase();
        await Servicio(api).EliminarContingenciaAsync("7");
        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Delete && s.Ruta == "contingencias/7");
    }

    [Fact]
    public async Task Mapea_los_tratamientos_y_quien_los_creo()
    {
        var t = Assert.Single(await Servicio(ApiBase()).ObtenerTratamientosAsync());

        Assert.Equal(("4", "Fríjol", "Pancoger", "Sin sublote", "Áfidos"), (t.Id, t.Cultivo, t.Unidad, t.Sublote, t.Origen));
        Assert.Equal((EstadoTratamiento.EnEjecucion, AprobacionTratamiento.Pendiente), (t.Estado, t.Aprobacion));
        Assert.Equal((Rol.Tecnico, "3", "2", 86400m), (t.CreadoPorRol, t.CreadoPorId, t.CultivoId, t.Costo));
    }

    [Fact]
    public async Task Registra_el_tratamiento_con_su_contingencia_de_origen()
    {
        var api = ApiBase();
        await Servicio(api).GuardarTratamientoAsync(NuevoTratamiento());

        var cuerpo = Cuerpo(api, "POST", "tratamientos-fitosanitarios");
        Assert.Equal((2, 7, "programado", "Aplicación dirigida"),
            (cuerpo.GetProperty("cultivoId").GetInt32(), cuerpo.GetProperty("contingenciaId").GetInt32(),
             cuerpo.GetProperty("estado").GetString(), cuerpo.GetProperty("metodoAplicacion").GetString()));
        Assert.False(cuerpo.TryGetProperty("aprobacion", out _)); // la decide el backend
    }

    [Fact]
    public async Task El_tratamiento_preventivo_no_lleva_contingencia()
    {
        var api = ApiBase();
        await Servicio(api).GuardarTratamientoAsync(NuevoTratamiento(OpcionesFitosanitario.OrigenPreventivo));
        Assert.False(Cuerpo(api, "POST", "tratamientos-fitosanitarios").TryGetProperty("contingenciaId", out _));
    }

    [Fact]
    public async Task Aprobar_uno_pendiente_registra_la_decision()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var pendiente = Assert.Single(await servicio.ObtenerTratamientosAsync());

        var aprobado = await servicio.GuardarTratamientoAsync(pendiente with { Aprobacion = AprobacionTratamiento.Aprobado, Observaciones = " Bien " });

        var cuerpo = Cuerpo(api, "POST", "tratamientos-fitosanitarios/4/aprobacion");
        Assert.Equal(("aprobado", "Bien"), (cuerpo.GetProperty("decision").GetString(), cuerpo.GetProperty("observaciones").GetString()));
        Assert.Equal(AprobacionTratamiento.Aprobado, aprobado.Aprobacion);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo.Method == "PATCH");
    }

    [Fact]
    public async Task De_uno_aprobado_solo_se_envia_el_estado()
    {
        var api = ApiBase(aprobacion: "aprobado");
        var servicio = Servicio(api);
        var t = Assert.Single(await servicio.ObtenerTratamientosAsync());

        await servicio.GuardarTratamientoAsync(t with { Aprobacion = AprobacionTratamiento.Aprobado, Estado = EstadoTratamiento.Finalizado });

        var cuerpo = Cuerpo(api, "PATCH", "tratamientos-fitosanitarios/4");
        Assert.Equal("finalizado", cuerpo.GetProperty("estado").GetString());
        Assert.Single(cuerpo.EnumerateObject());
    }

    [Fact]
    public async Task Corregir_uno_rechazado_envia_todos_los_datos()
    {
        var api = ApiBase(aprobacion: "rechazado");
        var servicio = Servicio(api);
        var t = Assert.Single(await servicio.ObtenerTratamientosAsync());

        await servicio.GuardarTratamientoAsync(t with { Aprobacion = AprobacionTratamiento.Pendiente, Dosis = "120 ml/100L" });

        var cuerpo = Cuerpo(api, "PATCH", "tratamientos-fitosanitarios/4");
        Assert.Equal(("120 ml/100L", 7), (cuerpo.GetProperty("dosis").GetString(), cuerpo.GetProperty("contingenciaId").GetInt32()));
        Assert.False(cuerpo.TryGetProperty("cultivoId", out _));
    }

    [Fact]
    public async Task Las_listas_salen_del_servidor()
    {
        var opciones = await Servicio(ApiBase()).ObtenerOpcionesAsync("2");

        Assert.Equal(["áfidos", "Trips"], opciones.Epas);
        Assert.Equal(["Ana Pérez"], opciones.Responsables); // solo activos
        Assert.Equal(["Áfidos", OpcionesFitosanitario.OrigenPreventivo], opciones.Origenes);
        Assert.Equal([OpcionesFitosanitario.OrigenPreventivo], (await Servicio(ApiBase()).ObtenerOpcionesAsync("99")).Origenes);
    }

    [Fact]
    public async Task Sin_permiso_para_la_wiki_el_formulario_sigue_funcionando()
    {
        var api = ApiBase().Responder("GET epas", HttpStatusCode.Forbidden, """{"message":"Sin permiso"}""");
        var opciones = await Servicio(api).ObtenerOpcionesAsync(null);
        Assert.Empty(opciones.Epas);
        Assert.NotEmpty(opciones.Responsables);
    }
}
