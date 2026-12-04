using System.Net;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Territory;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Territory;

/// <summary>
/// Territorio contra el contrato real de NestJS: UnidadProductivaOrmEntity (snake_case), LoteOrmEntity y
/// SubloteOrmEntity (GeoJSON [lng, lat], numeric como texto) y CultivoOrmEntity (camelCase, date "yyyy-MM-dd").
/// </summary>
public class ApiTerritorioServiceTests
{
    private const string Unidades = """
        [
          {"id":1,"nombre":"Pancoger","descripcion":"Cultivos de consumo","responsable_id":2,"estado":"en_seguimiento",
           "created_at":"2026-01-15T10:00:00.000Z","updated_at":"2026-01-15T10:00:00.000Z","deleted_at":null},
          {"id":2,"nombre":"Café","descripcion":null,"responsable_id":null,"estado":"inactiva",
           "created_at":"2025-11-10T10:00:00.000Z","updated_at":"2025-11-10T10:00:00.000Z","deleted_at":null}
        ]
        """;

    private const string Lotes = """
        [
          {"id":10,"nombre":"Lote 1","unidad_productiva_id":1,
           "geom":{"type":"Polygon","coordinates":[[[-75.28,2.93],[-75.2791,2.93],[-75.2791,2.9306],[-75.28,2.9306],[-75.28,2.93]]]},
           "areaM2":"6240.00","areaHa":"0.6240","centroide":{"type":"Point","coordinates":[-75.27955,2.9303]},
           "descripcion":null,"estado":"activo","created_at":"2026-01-16T00:00:00.000Z"},
          {"id":11,"nombre":"Lote 2","unidad_productiva_id":1,"geom":null,"areaM2":"3760.00","areaHa":"0.3760","centroide":null,
           "descripcion":"Descanso","estado":"inactivo"}
        ]
        """;

    private const string Sublotes = """
        [
          {"id":20,"nombre":"Sublote 1A","lote_id":10,
           "geom":{"type":"Polygon","coordinates":[[[-75.28,2.93],[-75.27955,2.93],[-75.27955,2.9306],[-75.28,2.93]]]},
           "areaM2":"3010.00","areaHa":"0.3010","centroide":{"type":"Point","coordinates":[-75.2798,2.9302]},
           "descripcion":"","estado":"activo"},
          {"id":21,"nombre":"Huérfano","lote_id":99,"geom":null,"areaM2":"1","centroide":null,"descripcion":"","estado":"activo"}
        ]
        """;

    private const string Cultivos = """
        [
          {"id":30,"nombreCultivo":"Fríjol","tipoCultivo":"Leguminosas","descripcion":null,"loteId":10,"subloteId":20,
           "encargadoId":2,"imgCultivo":"C:\\fotos\\frijol.jpg","fechaSiembra":"2026-09-02","fechaFinalizacion":null,
           "costoTotal":412500.5,"estado":"activo"},
          {"id":31,"nombreCultivo":"Maíz","tipoCultivo":"Granos","descripcion":"","loteId":10,"subloteId":null,
           "encargadoId":null,"imgCultivo":"https://agrosoft.co/maiz.jpg","fechaSiembra":"2026-03-01","fechaFinalizacion":"2026-08-01",
           "costoTotal":0,"estado":"finalizado"}
        ]
        """;

    private const string Usuarios = """
        [{"id":2,"nombre":"Laura","apellido":"Gómez","estado":"activo","rol":"ENCARGADO_TECNICO"},
         {"id":3,"nombre":"Andrés","apellido":"Torres","estado":"inactivo","rol":"APRENDIZ"}]
        """;

    private static readonly IReadOnlyList<PuntoGeografico> Cuadrado =
        [new(2.93, -75.28), new(2.93, -75.2791), new(2.9306, -75.2791), new(2.9306, -75.28)];

    private static ApiTerritorioService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static ApiFalsa ApiCompleta() => new ApiFalsa()
        .Responder("GET unidades-productivas", HttpStatusCode.OK, Unidades)
        .Responder("GET lotes", HttpStatusCode.OK, Lotes)
        .Responder("GET sublotes", HttpStatusCode.OK, Sublotes)
        .Responder("GET cultivos", HttpStatusCode.OK, Cultivos)
        .Responder("GET usuarios", HttpStatusCode.OK, Usuarios);

    private static Dictionary<string, string> Campos(SolicitudRegistrada solicitud)
    {
        using var cuerpo = JsonDocument.Parse(solicitud.Cuerpo!);
        return cuerpo.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
    }

    [Fact]
    public async Task ObtenerUnidades_CalculaTotalesYResuelveElResponsable()
    {
        var unidades = await Servicio(ApiCompleta()).ObtenerUnidadesAsync();

        Assert.Equal(2, unidades.Count);
        var pancoger = unidades[0];
        Assert.Equal(("1", "Pancoger", "2", "Laura Gómez", EstadoUnidad.EnSeguimiento), (pancoger.Id, pancoger.Nombre, pancoger.ResponsableId, pancoger.Responsable, pancoger.Estado));
        Assert.Equal(new DateOnly(2026, 1, 15), pancoger.FechaRegistro);

        // 2 lotes; 1 sublote (el huérfano no pertenece a ningún lote); 1 cultivo en curso (el otro está finalizado);
        // área = (6240 + 3760) m² = 1 ha.
        Assert.Equal((2, 1, 1, 1.0), (pancoger.LotesRegistrados, pancoger.SublotesRegistrados, pancoger.CultivosActivos, pancoger.AreaHa));

        var cafe = unidades[1];
        Assert.Equal((EstadoUnidad.Inactiva, "", null, "", 0, 0.0), (cafe.Estado, cafe.Descripcion, cafe.ResponsableId, cafe.Responsable, cafe.LotesRegistrados, cafe.AreaHa));
    }

    [Fact]
    public async Task ObtenerUnidades_SinPermisoParaUsuarios_MuestraLasUnidadesSinNombreDeResponsable()
    {
        var api = ApiCompleta().Responder("GET usuarios", HttpStatusCode.Forbidden, """{"statusCode":403,"message":"Forbidden resource"}""");

        var unidades = await Servicio(api).ObtenerUnidadesAsync();

        Assert.Equal(("2", ""), (unidades[0].ResponsableId, unidades[0].Responsable));
    }

    [Fact]
    public async Task ObtenerUnidad_ConIdQueNoEsDelServidor_DevuelveNullSinConsultar()
    {
        var api = ApiCompleta();

        Assert.Null(await Servicio(api).ObtenerUnidadAsync("unit-demo"));
        Assert.Empty(api.Solicitudes);
        Assert.Null(await Servicio(api).ObtenerUnidadAsync("77"));
    }

    [Fact]
    public async Task ObtenerLotes_ConvierteGeoJsonAlOrdenDelEscritorio()
    {
        var lotes = await Servicio(ApiCompleta()).ObtenerLotesAsync("1");

        Assert.Equal(2, lotes.Count);
        var lote = lotes[0];
        Assert.Equal(("10", "1", "Lote 1", EstadoArea.Activo, "", 6240.0), (lote.Id, lote.UnidadId, lote.Nombre, lote.Estado, lote.Descripcion, lote.AreaM2));

        // GeoJSON [lng, lat] cerrado → (lat, lng) sin repetir el primer vértice.
        Assert.Equal(Cuadrado, lote.Poligono);
        Assert.Equal(new PuntoGeografico(2.9303, -75.27955), lote.Centroide);

        // Sin geometría: polígono vacío y centroide neutro, sin fallar.
        Assert.Equal((EstadoArea.Inactivo, 0), (lotes[1].Estado, lotes[1].Poligono.Count));
        Assert.Empty(await Servicio(ApiCompleta()).ObtenerLotesAsync("2"));
    }

    [Fact]
    public async Task ObtenerSublotes_SoloLosDeLosLotesDeLaUnidad()
    {
        var sublotes = await Servicio(ApiCompleta()).ObtenerSublotesAsync("1");

        var sublote = Assert.Single(sublotes);
        Assert.Equal(("20", "10", 3, 3010.0), (sublote.Id, sublote.LoteId, sublote.Poligono.Count, sublote.AreaM2));
    }

    [Fact]
    public async Task ObtenerCultivos_MapeaCamposFechasYEstado()
    {
        var cultivos = await Servicio(ApiCompleta()).ObtenerCultivosAsync("1");

        Assert.Equal(2, cultivos.Count);
        var frijol = cultivos[0];
        Assert.Equal(("30", "1", "10", "20", "Fríjol", "Leguminosas", "2"), (frijol.Id, frijol.UnidadId, frijol.LoteId, frijol.SubloteId, frijol.Nombre, frijol.Tipo, frijol.EncargadoId));
        Assert.Equal((new DateOnly(2026, 9, 2), (DateOnly?)null, EstadoCultivo.Activo, 412500.5m), (frijol.FechaSiembra, frijol.FechaFinalizacion, frijol.Estado, frijol.CostoTotal));

        // Una ruta local guardada por otro equipo no sirve aquí; una URL sí.
        Assert.Null(frijol.Imagen);
        var maiz = cultivos[1];
        Assert.Equal((EstadoCultivo.Finalizado, new DateOnly(2026, 8, 1), "https://agrosoft.co/maiz.jpg", (string?)null), (maiz.Estado, maiz.FechaFinalizacion, maiz.Imagen, maiz.SubloteId));
    }

    [Fact]
    public async Task CrearUnidad_EnviaElContratoYDevuelveLaUnidadConTotales()
    {
        var api = ApiCompleta().Responder("POST unidades-productivas", HttpStatusCode.Created, """{"id":2,"nombre":"Café"}""");
        var nueva = new UnidadProductiva("", "  Café ", "Lote histórico", "2", "Laura Gómez", EstadoUnidad.EnRiesgo, DateOnly.MinValue, 0, 0, 0, 0);

        var guardada = await Servicio(api).GuardarUnidadAsync(nueva);

        var post = api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post);
        Assert.Equal(
            new Dictionary<string, string> { ["nombre"] = "Café", ["descripcion"] = "Lote histórico", ["responsable_id"] = "2", ["estado"] = "en_riesgo" },
            Campos(post));
        Assert.Equal("2", guardada.Id);
    }

    [Fact]
    public async Task EditarUnidad_UsaPatchConElId()
    {
        var api = ApiCompleta().Responder("PATCH unidades-productivas/1", HttpStatusCode.OK, """{"id":1}""");
        var unidad = new UnidadProductiva("1", "Pancoger", "", null, "", EstadoUnidad.Activa, DateOnly.MinValue, 0, 0, 0, 0);

        await Servicio(api).GuardarUnidadAsync(unidad);

        var patch = api.Solicitudes.Single(s => s.Metodo == HttpMethod.Patch);
        Assert.Equal("unidades-productivas/1", patch.Ruta);

        // Sin responsable no se envía responsable_id (los nulos se omiten).
        Assert.False(Campos(patch).ContainsKey("responsable_id"));
    }

    [Fact]
    public async Task CrearLote_EnviaCoordenadasLatLngYMapeaLaRespuestaDePostgis()
    {
        var respuesta = """
            {"id":12,"nombre":"Lote 3","unidad_productiva_id":1,
             "geom":{"type":"Polygon","coordinates":[[[-75.28,2.93],[-75.2791,2.93],[-75.2791,2.9306],[-75.28,2.9306],[-75.28,2.93]]]},
             "areaM2":6230.55,"areaHa":0.623,"centroide":{"type":"Point","coordinates":[-75.27955,2.9303]},"descripcion":"","estado":"activo"}
            """;
        var api = new ApiFalsa().Responder("POST lotes", HttpStatusCode.Created, respuesta);
        var lote = new Lote("", "1", "Lote 3", EstadoArea.Activo, "", Cuadrado, 0, new PuntoGeografico(0, 0));

        var guardado = await Servicio(api).GuardarLoteAsync(lote);

        var campos = Campos(api.Solicitudes.Single());
        Assert.Equal("1", campos["unidad_productiva_id"]);
        Assert.Equal("activo", campos["estado"]);
        Assert.Equal("""[{"lat":2.93,"lng":-75.28},{"lat":2.93,"lng":-75.2791},{"lat":2.9306,"lng":-75.2791},{"lat":2.9306,"lng":-75.28}]""", campos["coordenadas"]);

        // El área la calcula PostGIS; el escritorio se queda con la del servidor.
        Assert.Equal(("12", 6230.55), (guardado.Id, guardado.AreaM2));
    }

    [Fact]
    public async Task GuardarLote_ConMenosDeTresVertices_NoLlamaALaApi()
    {
        var api = new ApiFalsa();
        var lote = new Lote("", "1", "Lote", EstadoArea.Activo, "", [new(1, 1), new(2, 2)], 0, new PuntoGeografico(0, 0));

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).GuardarLoteAsync(lote));

        Assert.Equal(ErroresDatos.DatosInvalidos.Codigo, error.Error.Codigo);
        Assert.Empty(api.Solicitudes);
    }

    [Fact]
    public async Task CrearSublote_EnviaDescripcionAunqueEsteVacia()
    {
        var api = new ApiFalsa().Responder("POST sublotes", HttpStatusCode.Created, """{"id":22,"nombre":"1B","lote_id":10,"areaM2":"10.5","estado":"inactivo"}""");
        var sublote = new Sublote("", "10", "1B", EstadoArea.Inactivo, "", Cuadrado, 0, new PuntoGeografico(0, 0));

        var guardado = await Servicio(api).GuardarSubloteAsync(sublote);

        var campos = Campos(api.Solicitudes.Single());
        Assert.Equal(("", "10", "inactivo"), (campos["descripcion"], campos["lote_id"], campos["estado"]));
        Assert.Equal(("22", 10.5, EstadoArea.Inactivo), (guardado.Id, guardado.AreaM2, guardado.Estado));
    }

    [Fact]
    public async Task CrearCultivo_EnviaCamelCaseYFechasIsoSinLaFotoLocal()
    {
        var api = new ApiFalsa().Responder("POST cultivos", HttpStatusCode.Created,
            """{"id":32,"nombreCultivo":"Tomate","tipoCultivo":"Hortalizas","loteId":10,"subloteId":20,"encargadoId":2,"fechaSiembra":"2026-10-01","costoTotal":0,"estado":"en_desarrollo"}""");
        var cultivo = new Cultivo("", "1", "10", "20", "Tomate", "Hortalizas", new DateOnly(2026, 10, 1), null, EstadoCultivo.EnDesarrollo,
            "2", "", 0m, @"C:\fotos\tomate.jpg");

        var guardado = await Servicio(api).GuardarCultivoAsync(cultivo);

        var campos = Campos(api.Solicitudes.Single());
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["nombreCultivo"] = "Tomate", ["tipoCultivo"] = "Hortalizas", ["descripcion"] = "", ["loteId"] = "10",
                ["subloteId"] = "20", ["encargadoId"] = "2", ["fechaSiembra"] = "2026-10-01", ["fechaFinalizacion"] = "", ["costoTotal"] = "0", ["estado"] = "en_desarrollo",
            },
            campos);

        // La unidad es la del lote y la foto local se conserva en pantalla aunque no viaje al servidor.
        Assert.Equal(("32", "1", EstadoCultivo.EnDesarrollo, @"C:\fotos\tomate.jpg"), (guardado.Id, guardado.UnidadId, guardado.Estado, guardado.Imagen));
    }

    [Fact]
    public async Task EditarCultivo_FinalizadoEnviaFechaDeFinalizacionPorPatch()
    {
        var api = new ApiFalsa().Responder("PATCH cultivos/30", HttpStatusCode.OK,
            """{"id":30,"nombreCultivo":"Fríjol","tipoCultivo":"Leguminosas","loteId":10,"fechaSiembra":"2026-09-02","fechaFinalizacion":"2026-12-01","estado":"finalizado"}""");
        var cultivo = new Cultivo("30", "1", "10", null, "Fríjol", "Leguminosas", new DateOnly(2026, 9, 2), new DateOnly(2026, 12, 1),
            EstadoCultivo.Finalizado, null, "", 100m);

        var guardado = await Servicio(api).GuardarCultivoAsync(cultivo);

        var campos = Campos(api.Solicitudes.Single());
        Assert.Equal(("2026-12-01", "finalizado", "100"), (campos["fechaFinalizacion"], campos["estado"], campos["costoTotal"]));
        Assert.Equal(EstadoCultivo.Finalizado, guardado.Estado);
    }

    [Fact]
    public async Task ReabrirCultivo_EnviaFechaDeFinalizacionNulaParaBorrarla()
    {
        var api = new ApiFalsa().Responder("PATCH cultivos/30", HttpStatusCode.OK,
            """{"id":30,"nombreCultivo":"Fríjol","tipoCultivo":"Leguminosas","loteId":10,"fechaSiembra":"2026-09-02","fechaFinalizacion":null,"estado":"activo"}""");
        var cultivo = new Cultivo("30", "1", "10", null, "Fríjol", "Leguminosas", new DateOnly(2026, 9, 2), null,
            EstadoCultivo.Activo, null, "", 100m);

        var guardado = await Servicio(api).GuardarCultivoAsync(cultivo);

        using var cuerpo = JsonDocument.Parse(api.Solicitudes.Single().Cuerpo!);
        Assert.True(cuerpo.RootElement.TryGetProperty("fechaFinalizacion", out var fecha));
        Assert.Equal(JsonValueKind.Null, fecha.ValueKind);
        Assert.Equal((EstadoCultivo.Activo, (DateOnly?)null), (guardado.Estado, guardado.FechaFinalizacion));
    }

    [Fact]
    public async Task Eliminar_ConDependencias_DevuelveElMensajeDelBackend()
    {
        const string mensaje = "El lote no se puede eliminar porque tiene 1 sublotes, 2 cultivos. Elimina o mueve primero esos registros.";
        var api = new ApiFalsa().Responder("DELETE lotes/10", HttpStatusCode.Conflict, $$"""{"statusCode":409,"message":"{{mensaje}}"}""");

        var resultado = await Servicio(api).EliminarLoteAsync("10");

        Assert.False(resultado.EsExitoso);
        Assert.Equal(mensaje, resultado.Error!.Mensaje);
    }

    [Fact]
    public async Task Eliminar_SinSerAdministrador_DevuelveFalloSinPermiso()
    {
        var api = new ApiFalsa().Responder("DELETE cultivos/30", HttpStatusCode.Forbidden, """{"statusCode":403,"message":"Solo el administrador puede realizar esta acción"}""");

        var resultado = await Servicio(api).EliminarCultivoAsync("30");

        Assert.Equal(ErroresDatos.SinPermiso.Codigo, resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Eliminar_Exitoso_EIdDelModoSimulado_NoLanzan()
    {
        var api = new ApiFalsa()
            .Responder("DELETE sublotes/20", HttpStatusCode.OK, """{"mensaje":"El sublote se eliminó correctamente"}""")
            .Responder("DELETE unidades-productivas/1", HttpStatusCode.OK, "{}");

        Assert.True((await Servicio(api).EliminarSubloteAsync("20")).EsExitoso);
        Assert.True((await Servicio(api).EliminarUnidadAsync("1")).EsExitoso);
        var invalido = await Servicio(api).EliminarLoteAsync("lot-1");
        Assert.Equal(ErroresDatos.DatosInvalidos.Codigo, invalido.Error!.Codigo);
    }

    [Fact]
    public async Task ObtenerContextoCultivo_ResuelveNombresDeLaUbicacion()
    {
        var contexto = await Servicio(ApiCompleta()).ObtenerContextoCultivoAsync("30");

        Assert.Equal(new ContextoCultivo("30", "Fríjol", "1", "Pancoger", "10", "Lote 1", "20", "Sublote 1A"), contexto);
        Assert.Null(await Servicio(ApiCompleta()).ObtenerContextoCultivoAsync("999"));
        Assert.Null(await Servicio(ApiCompleta()).ObtenerContextoCultivoAsync("crop-1"));
    }

    [Fact]
    public async Task ObtenerResponsables_SoloUsuariosActivosOrdenados()
    {
        var responsables = await Servicio(ApiCompleta()).ObtenerResponsablesAsync();

        Assert.Equal([new PersonaResponsable("2", "Laura Gómez")], responsables);
    }

    [Theory]
    [InlineData("activa", EstadoUnidad.Activa)]
    [InlineData("en_seguimiento", EstadoUnidad.EnSeguimiento)]
    [InlineData("EN RIESGO", EstadoUnidad.EnRiesgo)]
    [InlineData("inactiva", EstadoUnidad.Inactiva)]
    [InlineData(null, EstadoUnidad.Activa)]
    public void EstadosDeUnidad_IdaYVuelta(string? codigo, EstadoUnidad esperado)
    {
        Assert.Equal(esperado, ApiTerritorioService.LeerEstadoUnidad(codigo));
        Assert.Equal(esperado, ApiTerritorioService.LeerEstadoUnidad(ApiTerritorioService.CodigoEstado(esperado)));
    }

    [Theory]
    [InlineData(EstadoCultivo.Activo)]
    [InlineData(EstadoCultivo.EnDesarrollo)]
    [InlineData(EstadoCultivo.Finalizado)]
    [InlineData(EstadoCultivo.Cancelado)]
    public void EstadosDeCultivo_IdaYVuelta(EstadoCultivo estado) =>
        Assert.Equal(estado, ApiTerritorioService.LeerEstadoCultivo(ApiTerritorioService.CodigoEstado(estado)));
}
