using System.Net;
using System.Text.Json;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Activities;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Activities;

/// <summary>
/// Actividades contra el contrato real de NestJS: armarVista() con responsables, reservas, usos, servicios, historial y
/// costos; POST /actividades con reservas; PATCH con historial; POST :id/completar, :id/servicios y :id/evidencias.
/// </summary>
public class ApiActividadesServiceTests
{
    private const string Unidades = """[{"id":3,"nombre":"Pancoger","estado":"activa"}]""";

    private const string Lotes = """[{"id":10,"nombre":"Lote 1","unidad_productiva_id":3,"estado":"activo"}]""";

    private const string Sublotes = """[{"id":20,"nombre":"Sublote 1A","lote_id":10,"descripcion":"","estado":"activo"}]""";

    private const string Cultivos = """
        [{"id":30,"nombreCultivo":"Maíz","loteId":10,"subloteId":20,"estado":"activo"},
         {"id":31,"nombreCultivo":"Fríjol","loteId":10,"subloteId":null,"estado":"finalizado"}]
        """;

    private const string Insumos = """
        [{"id":40,"nombre":"Urea","unidadUso":"g","stockPresentacion":"4.00","stockUso":"200000.00","stockReservado":"2500.00",
          "precioUnitarioUso":"2.40","almacenId":7,"tipoInsumo":"FERTILIZANTE","estado":"ACTIVO"},
         {"id":41,"nombre":"Pala","unidadUso":"und","stockPresentacion":"3.00","stockUso":"3.00","stockReservado":"0.00",
          "precioUnitarioUso":"0.00","almacenId":8,"tipoInsumo":"HERRAMIENTA","estado":"ACTIVO"}]
        """;

    private const string Usuarios = """
        [{"id":1,"nombre":"Ana","apellido":"Pérez","estado":"activo","rol":"ADMINISTRADOR"},
         {"id":3,"nombre":"Tomás","apellido":"Rojas","estado":"activo","rol":"ENCARGADO_TECNICO"},
         {"id":9,"nombre":"Inactivo","apellido":"X","estado":"inactivo","rol":"APRENDIZ"}]
        """;

    private const string Actividad5 = """
        {"id":5,"nombre":"Fertilización","tipo":"Fertilización","subtipo":null,"loteId":10,"subLoteId":20,"cultivoId":30,
         "fecha":"2026-12-05T12:00:00.000Z","horasActividad":4,"precioHoraActividad":9000,"descripcion":"Aplicar urea",
         "estado":"en_progreso","cantidadPlantas":120,"createdAt":"2026-12-02T15:00:00.000Z",
         "responsables":[{"usuarioId":3,"nombre":"Tomás Rojas","horas":3,"precioHora":9000,"costo":27000},
                         {"usuarioId":1,"nombre":"Ana Pérez","horas":1,"precioHora":9000,"costo":9000}],
         "reservasInsumos":[{"insumoId":40,"cantidad":2500}],
         "herramientas":[{"insumoId":41,"horasEstimadas":2}],
         "usosInsumos":[],"usosHerramientas":[],
         "servicios":[{"id":1,"nombre":"Tractor","maquinariaId":null,"horas":2,"precioHora":50000,"costo":100000}],
         "historial":[{"id":2,"fecha":"2026-12-03T14:00:00.000Z","usuario":"Tomás Rojas","motivo":"Inicio de labores",
                       "cambios":{"estado":{"antes":"pendiente","despues":"en_progreso"}}}],
         "costos":{"manoObra":36000,"insumos":0,"servicios":100000,"depreciacion":0,"total":136000},
         "ultimoMotivo":"Inicio de labores"}
        """;

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("GET unidades-productivas", HttpStatusCode.OK, Unidades)
        .Responder("GET lotes", HttpStatusCode.OK, Lotes)
        .Responder("GET sublotes", HttpStatusCode.OK, Sublotes)
        .Responder("GET cultivos", HttpStatusCode.OK, Cultivos)
        .Responder("GET insumos", HttpStatusCode.OK, Insumos)
        .Responder("GET categorias", HttpStatusCode.OK, "[]")
        .Responder("GET proveedores", HttpStatusCode.OK, "[]")
        .Responder("GET almacenes", HttpStatusCode.OK, """[{"id":7,"nombre":"Bodega principal","ubicacion":"Sede"},{"id":8,"nombre":"Taller","ubicacion":"Patio"}]""")
        .Responder("GET usuarios", HttpStatusCode.OK, Usuarios)
        .Responder("GET actividades", HttpStatusCode.OK, $"[{Actividad5}]")
        .Responder("GET actividades/5", HttpStatusCode.OK, Actividad5)
        .Responder("GET actividades/5/evidencias", HttpStatusCode.OK, """[{"id":1,"actividadId":5,"descripcion":"foto.jpg"}]""");

    private static ApiActividadesService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    private static Actividad Nueva(EstadoActividad estado = EstadoActividad.Pendiente, string cultivo = "Maíz", string? cultivoId = null) => new(
        string.Empty, "Deshierba", "3", "Pancoger", "Lote 1", cultivo, "Mantenimiento", "Deshierba", new DateOnly(2026, 12, 10), new TimeOnly(7, 30),
        "Tomás Rojas", "Limpieza de calles", [], [], 0, estado, 0, CultivoId: cultivoId);

    private static DetalleActividad DetalleNuevo(IReadOnlyList<InsumoActividad>? insumos = null, IReadOnlyList<HerramientaActividad>? herramientas = null) =>
        DetalleActividad.Vacio("Tomás Rojas") with
        {
            Plantas = 50,
            Responsables = [new ResponsableActividad("Tomás Rojas", 4, 8000, "Responsable principal")],
            Insumos = insumos ?? [],
            Herramientas = herramientas ?? [],
        };

    // ── Lectura ──

    [Fact]
    public async Task ObtenerActividades_TraduceIdsEstadoFechaLocalYCosto()
    {
        var actividades = await Servicio(ApiBase()).ObtenerActividadesAsync();

        var a = Assert.Single(actividades);
        Assert.Equal("5", a.Id);
        Assert.Equal("Pancoger", a.Unidad);
        Assert.Equal("3", a.UnidadId);
        Assert.Equal("Lote 1", a.Lote);
        Assert.Equal("Maíz", a.Cultivo);
        Assert.Equal("General", a.Subtipo);
        Assert.Equal("Tomás Rojas", a.Responsable);
        Assert.Equal(EstadoActividad.EnProgreso, a.Estado);
        Assert.Equal(136000m, a.Costo);
        Assert.Equal(["Urea"], a.Insumos);
        Assert.Equal(["Pala"], a.Herramientas);
        var local = DateTimeOffset.Parse("2026-12-05T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture).ToLocalTime().DateTime;
        Assert.Equal(DateOnly.FromDateTime(local), a.Fecha);
        Assert.Equal(TimeOnly.FromDateTime(local), a.Hora);
        Assert.Equal("30", a.CultivoId);
    }

    [Fact]
    public async Task ObtenerDetalle_UsaResponsablesReservasServiciosEvidenciasEHistorialReales()
    {
        var detalle = await Servicio(ApiBase()).ObtenerDetalleAsync("5");

        Assert.Equal(4, detalle.Horas);
        Assert.Equal(9000m, detalle.TarifaHora);
        Assert.Equal(120, detalle.Plantas);
        Assert.Equal("Inicio de labores", detalle.MotivoCambio);
        Assert.Equal(["Tomás Rojas", "Ana Pérez"], detalle.Responsables.Select(r => r.Nombre));
        Assert.Equal("Responsable principal", detalle.Responsables[0].Rol);
        var urea = Assert.Single(detalle.Insumos);
        Assert.Equal(("Urea", 2500d, 0d, "g", 2.40m, "Bodega principal"), (urea.Nombre, urea.Reservado, urea.Usado, urea.Unidad, urea.CostoUnitario, urea.Almacen));
        Assert.Equal(197500, urea.DisponibleDespues);
        var pala = Assert.Single(detalle.Herramientas);
        Assert.Equal(("Pala", "Herramienta", 2d, "Taller"), (pala.Nombre, pala.Tipo, pala.Horas, pala.Almacen));
        Assert.Equal(("Tractor", 100000m), (detalle.Servicios[0].Nombre, detalle.Servicios[0].Costo));
        Assert.Equal(new CostosActividad(36000, 0, 100000, 0), detalle.Costos);
        Assert.Equal(["foto.jpg"], detalle.EvidenciasCargadas);
        Assert.NotNull(detalle.Historial);
        Assert.Equal("Estado cambiado a En progreso", detalle.Historial![0].Titulo);
        Assert.Equal("Tomás Rojas", detalle.Historial[0].Usuario);
        Assert.Equal("Actividad programada", detalle.Historial[^1].Titulo);
    }

    [Theory]
    [InlineData("pendiente", EstadoActividad.Pendiente)]
    [InlineData("en_progreso", EstadoActividad.EnProgreso)]
    [InlineData("En progreso", EstadoActividad.EnProgreso)]
    [InlineData("en_proceso", EstadoActividad.EnProgreso)]
    [InlineData("completada", EstadoActividad.Completada)]
    [InlineData(null, EstadoActividad.Pendiente)]
    public void LeerEstado_AceptaLasVariantesDelBackend(string? estado, EstadoActividad esperado) =>
        Assert.Equal(esperado, ApiActividadesService.LeerEstado(estado));

    [Fact]
    public async Task Reservables_DescuentanReservadoYHerramientasOcupadas()
    {
        var servicio = Servicio(ApiBase());

        var insumo = Assert.Single(await servicio.ObtenerInsumosReservablesAsync());
        var herramienta = Assert.Single(await servicio.ObtenerHerramientasReservablesAsync());

        Assert.Equal(("40", 197500d, 2.40m, "Bodega principal"), (insumo.ItemId, insumo.Disponible, insumo.CostoUnitario, insumo.Almacen));
        Assert.Equal(("41", 3, 2, "Taller"), (herramienta.ItemId, herramienta.Total, herramienta.Disponible, herramienta.Almacen));
    }

    [Fact]
    public async Task Opciones_SonLotesCultivosAbiertosYUsuariosActivosDelServidor()
    {
        var opciones = await Servicio(ApiBase()).ObtenerOpcionesAsync();

        Assert.Equal(["Lote 1"], opciones.Lotes);
        Assert.Equal(["Sin sublote", "Sublote 1A"], opciones.Sublotes);
        Assert.Equal(["Maíz"], opciones.Cultivos);
        Assert.Equal(["Ana Pérez", "Tomás Rojas"], opciones.Personal);
    }

    // ── Registrar ──

    [Fact]
    public async Task Registrar_EnviaCultivoResponsablesYReservasPorId()
    {
        var api = ApiBase().Responder("POST actividades", HttpStatusCode.Created, Actividad5);
        var detalle = DetalleNuevo(
            [new InsumoActividad("Urea", 1000, 0, "g", 2.4m, "Bodega principal", 0)],
            [new HerramientaActividad("Pala", "Herramienta", 3, 0, 1, "Taller")]);

        var creada = await Servicio(api).RegistrarAsync(Nueva(), detalle);

        var cuerpo = Cuerpo(api, "POST", "actividades");
        Assert.Equal(30, cuerpo.GetProperty("cultivoId").GetInt32());
        Assert.Equal("2026-12-10T07:30:00", cuerpo.GetProperty("fecha").GetString());
        Assert.Equal("pendiente", cuerpo.GetProperty("estado").GetString());
        Assert.Equal(50, cuerpo.GetProperty("cantidadPlantas").GetInt32());
        Assert.False(cuerpo.TryGetProperty("loteId", out _));
        var responsable = Assert.Single(cuerpo.GetProperty("responsables").EnumerateArray());
        Assert.Equal((3, 4d, 8000m), (responsable.GetProperty("usuarioId").GetInt32(), responsable.GetProperty("horas").GetDouble(), responsable.GetProperty("precioHora").GetDecimal()));
        var reserva = Assert.Single(cuerpo.GetProperty("insumos").EnumerateArray());
        Assert.Equal((40, 1000d), (reserva.GetProperty("insumoId").GetInt32(), reserva.GetProperty("cantidad").GetDouble()));
        var herramienta = Assert.Single(cuerpo.GetProperty("herramientas").EnumerateArray());
        Assert.Equal((41, 3d), (herramienta.GetProperty("insumoId").GetInt32(), herramienta.GetProperty("horasEstimadas").GetDouble()));
        Assert.Equal("5", creada.Id);
    }

    [Fact]
    public async Task Registrar_CompletadaSeCreaPendienteYLuegoSeCompleta()
    {
        var api = ApiBase()
            .Responder("POST actividades", HttpStatusCode.Created, Actividad5)
            .Responder("POST actividades/5/completar", HttpStatusCode.Created, Actividad5.Replace("\"en_progreso\"", "\"completada\"", StringComparison.Ordinal));

        var creada = await Servicio(api).RegistrarAsync(Nueva(EstadoActividad.Completada), DetalleNuevo());

        Assert.Equal("pendiente", Cuerpo(api, "POST", "actividades").GetProperty("estado").GetString());
        Assert.Contains(api.Solicitudes, s => s.Ruta == "actividades/5/completar");
        Assert.Equal(EstadoActividad.Completada, creada.Estado);
    }

    [Fact]
    public async Task Registrar_CultivoQueNoExiste_NoEnviaNada()
    {
        var api = ApiBase();

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).RegistrarAsync(Nueva(cultivo: "Café"), DetalleNuevo()));

        Assert.Contains("«Café» no está registrado", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task Registrar_ResponsableQueNoEsUsuario_NoEnviaNada()
    {
        var api = ApiBase();
        var detalle = DetalleNuevo() with { Responsables = [new ResponsableActividad("Laura Gómez", 2, 8000, "Responsable principal")] };

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).RegistrarAsync(Nueva(), detalle));

        Assert.Contains("Laura Gómez", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task Registrar_HerramientaSinHorasOConVariasUnidades_SeRechaza()
    {
        var servicio = Servicio(ApiBase());

        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.RegistrarAsync(Nueva(), DetalleNuevo(herramientas: [new HerramientaActividad("Pala", "Herramienta", 0, 0, 1, "Taller")])));
        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.RegistrarAsync(Nueva(), DetalleNuevo(herramientas: [new HerramientaActividad("Pala", "Herramienta", 2, 0, 2, "Taller")])));
    }

    [Fact]
    public async Task Registrar_StockInsuficiente_MuestraElMensajeDelBackend()
    {
        var api = ApiBase().Responder("POST actividades", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":"No hay suficiente «Urea» disponible: pides 999999 g y hay 197500"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            Servicio(api).RegistrarAsync(Nueva(), DetalleNuevo([new InsumoActividad("Urea", 999999, 0, "g", 2.4m, "Bodega principal", 0)])));

        Assert.Contains("No hay suficiente «Urea»", ex.Message, StringComparison.Ordinal);
    }

    // ── Editar, estado, servicios, evidencias ──

    [Fact]
    public async Task GuardarActividad_EnviaPatchConFechaLocal()
    {
        var api = ApiBase().Responder("PATCH actividades/5", HttpStatusCode.OK, Actividad5);
        var actividad = (await Servicio(api).ObtenerActividadAsync("5"))! with { Descripcion = "Nueva descripción" };

        await Servicio(api).GuardarActividadAsync(actividad);

        var cuerpo = Cuerpo(api, "PATCH", "actividades/5");
        Assert.Equal("Nueva descripción", cuerpo.GetProperty("descripcion").GetString());
        Assert.False(cuerpo.TryGetProperty("estado", out _));
    }

    [Fact]
    public async Task GuardarDetalle_HorasYTarifa_ReparteEntreResponsables()
    {
        var api = ApiBase().Responder("PATCH actividades/5", HttpStatusCode.OK, Actividad5);
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");

        await servicio.GuardarDetalleAsync("5", detalle with { Horas = 8, TarifaHora = 10000 });

        var responsables = Cuerpo(api, "PATCH", "actividades/5").GetProperty("responsables").EnumerateArray().ToList();
        Assert.Equal([(3, 6d, 10000m), (1, 2d, 10000m)],
            responsables.Select(r => (r.GetProperty("usuarioId").GetInt32(), r.GetProperty("horas").GetDouble(), r.GetProperty("precioHora").GetDecimal())));
    }

    [Fact]
    public async Task GuardarDetalle_ServicioNuevo_SeRegistra()
    {
        var api = ApiBase().Responder("POST actividades/5/servicios", HttpStatusCode.Created);
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");

        await servicio.GuardarDetalleAsync("5", detalle with { Servicios = [.. detalle.Servicios, new ServicioActividad("Fumigación", "Proveedor", 1.5, 40000)] });

        var cuerpo = Cuerpo(api, "POST", "actividades/5/servicios");
        Assert.Equal(("Fumigación", 1.5, 40000m), (cuerpo.GetProperty("nombreServicio").GetString(), cuerpo.GetProperty("horas").GetDouble(), cuerpo.GetProperty("precioHora").GetDecimal()));
        Assert.Single(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task GuardarDetalle_ReservaNueva_SeConservaEnMemoriaSinEnviar()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");
        var urea = new InsumoActividad("Urea", 10, 0, "g", 2.4m, "Bodega principal", 0);
        var pala = new HerramientaActividad("Pala", "Herramienta", 0, 0, 1, "Taller");

        await servicio.GuardarDetalleAsync("5", detalle with { Insumos = [.. detalle.Insumos, urea], Herramientas = [.. detalle.Herramientas, pala] });

        // El backend no descuenta del disponible una reserva posterior al registro ni acepta 0 horas: no se envía nada.
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
        var releido = await servicio.ObtenerDetalleAsync("5");
        Assert.Equal(urea, releido.Insumos[^1]);
        Assert.Equal(pala, releido.Herramientas[^1]);
        Assert.Equal(detalle.Insumos.Count + 1, releido.Insumos.Count);
    }

    [Fact]
    public async Task Completar_NoEnviaElUsoDeReservasQueSoloEstanEnMemoria()
    {
        var api = ApiBase().Responder("POST actividades/5/completar", HttpStatusCode.Created, Actividad5);
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");
        await servicio.GuardarDetalleAsync("5",
            detalle with { Insumos = [.. detalle.Insumos, new InsumoActividad("Urea", 10, 0, "g", 2.4m, "Bodega principal", 0)] });
        var conLocal = await servicio.ObtenerDetalleAsync("5");

        await servicio.GuardarDetalleAsync("5", conLocal with { Insumos = [conLocal.Insumos[0], conLocal.Insumos[^1] with { Usado = 8 }] });
        await servicio.CambiarEstadoAsync("5", EstadoActividad.Completada, "Labor terminada");

        var cuerpo = Cuerpo(api, "POST", "actividades/5/completar");
        Assert.False(cuerpo.TryGetProperty("insumos", out var insumos) && insumos.GetArrayLength() > 0);
    }

    [Fact]
    public async Task GuardarDetalle_ProveedorDelServicio_SeConservaEnMemoria()
    {
        var api = ApiBase().Responder("POST actividades/5/servicios", HttpStatusCode.Created);
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");
        Assert.Equal("—", detalle.Servicios[0].Proveedor);

        await servicio.GuardarDetalleAsync("5", detalle with { Servicios = [detalle.Servicios[0] with { Proveedor = "Maquinaria del Huila" }] });

        Assert.Equal("Maquinaria del Huila", (await servicio.ObtenerDetalleAsync("5")).Servicios[0].Proveedor);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
    }

    [Fact]
    public async Task UsoReal_SeEnviaAlCompletarConElMotivo()
    {
        var api = ApiBase().Responder("POST actividades/5/completar", HttpStatusCode.Created, Actividad5);
        var servicio = Servicio(api);
        var detalle = await servicio.ObtenerDetalleAsync("5");

        await servicio.GuardarDetalleAsync("5", detalle with { Insumos = [detalle.Insumos[0] with { Usado = 2000 }] });
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
        Assert.Equal(2000, (await servicio.ObtenerDetalleAsync("5")).Insumos[0].Usado);

        await servicio.CambiarEstadoAsync("5", EstadoActividad.Completada, "Labor terminada");

        var cuerpo = Cuerpo(api, "POST", "actividades/5/completar");
        Assert.Equal("Labor terminada", cuerpo.GetProperty("motivo").GetString());
        var uso = Assert.Single(cuerpo.GetProperty("insumos").EnumerateArray());
        Assert.Equal((40, 2000d), (uso.GetProperty("insumoId").GetInt32(), uso.GetProperty("cantidadUsada").GetDouble()));
    }

    [Fact]
    public async Task CambiarEstado_PendienteOEnProgreso_UsaPatchConMotivo()
    {
        var api = ApiBase().Responder("PATCH actividades/5", HttpStatusCode.OK, Actividad5);

        await Servicio(api).CambiarEstadoAsync("5", EstadoActividad.Pendiente, "Lluvia");

        var cuerpo = Cuerpo(api, "PATCH", "actividades/5");
        Assert.Equal(("pendiente", "Lluvia"), (cuerpo.GetProperty("estado").GetString(), cuerpo.GetProperty("motivo").GetString()));
    }

    [Fact]
    public async Task CambiarEstado_ReabrirCompletada_SeRechaza()
    {
        var api = ApiBase().Responder("GET actividades/5", HttpStatusCode.OK, Actividad5.Replace("\"en_progreso\"", "\"completada\"", StringComparison.Ordinal));

        await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).CambiarEstadoAsync("5", EstadoActividad.EnProgreso, string.Empty));

        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
    }

    [Fact]
    public async Task AgregarEvidencia_EnviaLaImagenEnBase64()
    {
        var api = ApiBase().Responder("POST actividades/5/evidencias", HttpStatusCode.Created);
        var ruta = Path.Combine(Path.GetTempPath(), $"evidencia-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(ruta, [1, 2, 3]);
        try
        {
            await Servicio(api).AgregarEvidenciaAsync("5", ruta);
        }
        finally
        {
            File.Delete(ruta);
        }

        var cuerpo = Cuerpo(api, "POST", "actividades/5/evidencias");
        Assert.Equal(Path.GetFileName(ruta), cuerpo.GetProperty("descripcion").GetString());
        Assert.Equal("data:image/png;base64,AQID", Assert.Single(cuerpo.GetProperty("imagenes").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task AgregarEvidencia_FormatoNoAdmitido_SeRechaza() =>
        await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(ApiBase()).AgregarEvidenciaAsync("5", "documento.pdf"));

    // ── Calendario (AC5) ──

    private const string TareaCalendario7 = """
        {"id":7,"titulo":"Revisar riego","descripcion":"Goteo del lote 1","unidad":"Pancoger","responsable":"Ana Pérez",
         "fecha":"2026-12-12","hora":"08:30","prioridad":"alta","estado":"pendiente"}
        """;

    private static ApiFalsa ApiCalendario(string tareasCalendario = "[]") => ApiBase()
        .Responder("GET tareas-calendario", HttpStatusCode.OK, tareasCalendario);

    private static ApiTareasService Tareas(ApiFalsa api, TimeProvider? reloj = null) =>
        new(Servicio(api), api.Cliente(new SessionService()), reloj);

    [Fact]
    public async Task Tareas_SonLasActividadesConEstadoVencidoSiYaPasaron()
    {
        var reloj = new RelojFijo(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));
        var pendiente = Actividad5.Replace("\"en_progreso\"", "\"pendiente\"", StringComparison.Ordinal);
        var tareas = Tareas(ApiCalendario().Responder("GET actividades", HttpStatusCode.OK, $"[{pendiente}]"), reloj);

        var tarea = Assert.Single(await tareas.ObtenerTareasAsync());

        Assert.Equal(("5", "Fertilización", "Pancoger", "Tomás Rojas", EstadoTarea.Vencida), (tarea.Id, tarea.Titulo, tarea.Unidad, tarea.Responsable, tarea.Estado));
        Assert.Equal(PrioridadTareaCalendario.Media, tarea.Prioridad);
        Assert.Contains("Pancoger", tareas.Unidades);
    }

    [Fact]
    public async Task Tareas_IncluyenLasDelCalendarioYLaPrioridadGuardadaDeLaActividad()
    {
        var conPrioridad = Actividad5.Replace("\"ultimoMotivo\"", "\"prioridad\":\"baja\",\"ultimoMotivo\"", StringComparison.Ordinal);
        var api = ApiCalendario($"[{TareaCalendario7}]").Responder("GET actividades", HttpStatusCode.OK, $"[{conPrioridad}]");

        var lista = await Tareas(api).ObtenerTareasAsync();

        var actividad = Assert.Single(lista, t => t.Id == "5");
        Assert.Equal(PrioridadTareaCalendario.Baja, actividad.Prioridad);
        var propia = Assert.Single(lista, t => t.Id == "tc-7");
        Assert.Equal(("Revisar riego", "Pancoger", "Ana Pérez", new DateOnly(2026, 12, 12), new TimeOnly(8, 30), PrioridadTareaCalendario.Alta, EstadoTarea.Pendiente),
            (propia.Titulo, propia.Unidad, propia.Responsable, propia.Fecha, propia.Hora, propia.Prioridad, propia.Estado));
    }

    [Fact]
    public async Task Tareas_CrearEditarYEliminarDelCalendario_SeGuardanEnElServidor()
    {
        var api = ApiCalendario($"[{TareaCalendario7}]")
            .Responder("POST tareas-calendario", HttpStatusCode.Created, TareaCalendario7.Replace("\"id\":7", "\"id\":8", StringComparison.Ordinal))
            .Responder("PATCH tareas-calendario/7", HttpStatusCode.OK, TareaCalendario7)
            .Responder("DELETE tareas-calendario/7", HttpStatusCode.OK, """{"id":7,"eliminada":true}""");
        var tareas = Tareas(api);
        var propia = Assert.Single(await tareas.ObtenerTareasAsync(), t => t.Id == "tc-7");

        var nueva = await tareas.GuardarTareaAsync(propia with { Id = string.Empty, Titulo = "Podar", Estado = EstadoTarea.EnProgreso });
        var creada = Cuerpo(api, "POST", "tareas-calendario");
        Assert.Equal(("Podar", "2026-12-12", "08:30", "alta", "en_progreso"),
            (creada.GetProperty("titulo").GetString(), creada.GetProperty("fecha").GetString(), creada.GetProperty("hora").GetString(),
             creada.GetProperty("prioridad").GetString(), creada.GetProperty("estado").GetString()));
        Assert.Equal("tc-8", nueva.Id);

        await tareas.GuardarTareaAsync(propia with { Prioridad = PrioridadTareaCalendario.Baja });
        Assert.Equal("baja", Cuerpo(api, "PATCH", "tareas-calendario/7").GetProperty("prioridad").GetString());

        await tareas.EliminarTareaAsync("tc-7");
        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Delete && s.Ruta == "tareas-calendario/7");
    }

    [Fact]
    public async Task Tareas_EditarUnaActividad_EnviaSoloLoQueCambio()
    {
        var api = ApiCalendario().Responder("PATCH actividades/5", HttpStatusCode.OK, Actividad5);
        var tareas = Tareas(api);
        var original = Assert.Single(await tareas.ObtenerTareasAsync());

        await tareas.GuardarTareaAsync(original with { Titulo = "Fertilización foliar", Prioridad = PrioridadTareaCalendario.Alta, Responsable = "Ana Pérez" });

        var cuerpo = Cuerpo(api, "PATCH", "actividades/5");
        Assert.Equal(("Fertilización foliar", "alta"), (cuerpo.GetProperty("nombre").GetString(), cuerpo.GetProperty("prioridad").GetString()));
        Assert.False(cuerpo.TryGetProperty("fecha", out _));
        Assert.False(cuerpo.TryGetProperty("descripcion", out _));
        Assert.False(cuerpo.TryGetProperty("estado", out _));

        // Ana pasa a ser la responsable principal con las horas y la tarifa de Tomás; Tomás deja la actividad.
        var responsables = cuerpo.GetProperty("responsables").EnumerateArray()
            .Select(r => (r.GetProperty("usuarioId").GetInt32(), r.GetProperty("horas").GetDouble(), r.GetProperty("precioHora").GetDecimal()))
            .ToList();
        Assert.Equal([(1, 3d, 9000m)], responsables);
    }

    [Fact]
    public async Task Tareas_SinCambiosEnLaActividad_NoEnviaNada()
    {
        var api = ApiCalendario();
        var tareas = Tareas(api);
        var original = Assert.Single(await tareas.ObtenerTareasAsync());

        await tareas.GuardarTareaAsync(original);

        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
    }

    [Fact]
    public async Task Tareas_CompletarUnaActividad_UsaCompletarParaDescontarElInventario()
    {
        var completada = Actividad5.Replace("\"en_progreso\"", "\"completada\"", StringComparison.Ordinal);
        var api = ApiCalendario().Responder("POST actividades/5/completar", HttpStatusCode.OK, completada);
        var tareas = Tareas(api);
        var original = Assert.Single(await tareas.ObtenerTareasAsync());

        await tareas.GuardarTareaAsync(original with { Estado = EstadoTarea.Completada });

        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Post && s.Ruta == "actividades/5/completar");
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Patch);
    }

    [Fact]
    public async Task Tareas_EliminarUnaActividad_LlamaADeleteYMuestraElMotivoDelServidor()
    {
        const string mensaje = "Solo se puede eliminar una actividad pendiente: esta ya se inició o se completó";
        var api = ApiCalendario().Responder("DELETE actividades/5", HttpStatusCode.BadRequest, $$"""{"statusCode":400,"message":"{{mensaje}}"}""");

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() => Tareas(api).EliminarTareaAsync("5"));

        Assert.Contains(mensaje, error.Message, StringComparison.Ordinal);
        Assert.Contains(api.Solicitudes, s => s.Metodo == HttpMethod.Delete && s.Ruta == "actividades/5");
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
