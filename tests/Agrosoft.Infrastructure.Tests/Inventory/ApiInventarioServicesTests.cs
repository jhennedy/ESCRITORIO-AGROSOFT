using System.Net;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Inventory;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Inventory;

/// <summary>
/// Inventario contra el contrato real de NestJS: InsumoOrmEntity (camelCase, numeric como texto), catálogos
/// (categorías, proveedores, almacenes), movimientos-insumos y las reservas de cada actividad.
/// </summary>
public class ApiInventarioServicesTests
{
    private const string Categorias = """
        [{"id":1,"nombre":"Fertilizante","descripcion":"Abonos","tipo":"Insumo"},
         {"id":2,"nombre":"Herramienta manual","descripcion":"","tipo":"Herramienta"}]
        """;

    private const string Proveedores = """[{"id":5,"nombre":"Agroinsumos del Huila"}]""";

    private const string Almacenes = """
        [{"id":7,"nombre":"Bodega principal","descripcion":"","ubicacion":"Sede"},
         {"id":8,"nombre":"Taller","descripcion":null,"ubicacion":"Patio"}]
        """;

    private const string Insumos = """
        [
          {"id":40,"nombre":"Urea","descripcion":"Nitrogenado","presentacionTipo":"Bulto","presentacionCantidad":"50.00",
           "presentacionUnidad":"kg","unidadUso":"g","tipoMateria":"Sólido","factorConversionUso":"50000.0000",
           "stockPresentacion":"4.00","stockUso":"200000.00","stockReservado":"2500.00","stockMinimo":"10000.00",
           "precioUnitarioPresentacion":"120000.00","precioUnitarioUso":"2.40","valorInventario":"480000.00",
           "costoAdquisicion":null,"valorResidual":null,"vidaUtilHoras":null,"horasUsadas":null,
           "categoriaId":1,"almacenId":7,"proveedorId":5,"tipoInsumo":"FERTILIZANTE","estado":"ACTIVO",
           "fechaAdquisicion":null,"fechaUltimoMantenimiento":null,"fechaBaja":null},
          {"id":41,"nombre":"Pala","descripcion":"","presentacionTipo":"Unidad","presentacionCantidad":"1.00",
           "presentacionUnidad":"und","unidadUso":"und","tipoMateria":"No aplica","factorConversionUso":"1.0000",
           "stockPresentacion":"10.00","stockUso":"10.00","stockReservado":"0.00","stockMinimo":"2.00",
           "precioUnitarioPresentacion":"0.00","precioUnitarioUso":"0.00","costoAdquisicion":"350000.00",
           "valorResidual":"0.00","vidaUtilHoras":0,"horasUsadas":0,
           "categoriaId":2,"almacenId":8,"proveedorId":5,"tipoInsumo":"HERRAMIENTA","estado":"MANTENIMIENTO",
           "fechaAdquisicion":"2026-11-09","fechaUltimoMantenimiento":"2026-08-20","fechaBaja":null}
        ]
        """;

    private static ApiFalsa ApiCatalogos() => new ApiFalsa()
        .Responder("GET categorias", HttpStatusCode.OK, Categorias)
        .Responder("GET proveedores", HttpStatusCode.OK, Proveedores)
        .Responder("GET almacenes", HttpStatusCode.OK, Almacenes);

    private static Dictionary<string, string> Campos(SolicitudRegistrada solicitud)
    {
        using var cuerpo = JsonDocument.Parse(solicitud.Cuerpo!);
        return cuerpo.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
    }

    private static ItemInventario ItemNuevo(string categoria = "Fertilizante", string proveedor = "Agroinsumos del Huila") => new(
        string.Empty, "Abono orgánico", TipoItem.Insumo, categoria, proveedor, "Bodega principal", "Sólido", EstadoItem.Activo,
        "Compostado", "Bulto", 50, "kg", "g", 50000, 3, 150000, 0, 5000, 42000);

    // ── Insumos ──

    [Fact]
    public async Task ObtenerItems_TraduceIdsANombresYNumericosEnTexto()
    {
        var api = ApiCatalogos().Responder("GET insumos", HttpStatusCode.OK, Insumos);

        var items = await new ApiInventarioService(api.Cliente(new SessionService())).ObtenerItemsAsync();

        var urea = items.Single(i => i.Id == "40");
        Assert.Equal(TipoItem.Insumo, urea.Tipo);
        Assert.Equal("Fertilizante", urea.Categoria);
        Assert.Equal("Agroinsumos del Huila", urea.Proveedor);
        Assert.Equal("Bodega principal", urea.Almacen);
        Assert.Equal(50000, urea.FactorConversion);
        Assert.Equal(200000, urea.StockUso);
        Assert.Equal(2500, urea.Reservado);
        Assert.Equal(120000m, urea.PrecioPresentacion);
        Assert.Equal(EstadoItem.Disponible, urea.Estado);
    }

    [Fact]
    public async Task ObtenerItems_HerramientaEnMantenimientoConFechas()
    {
        var api = ApiCatalogos().Responder("GET insumos", HttpStatusCode.OK, Insumos);

        var pala = (await new ApiInventarioService(api.Cliente(new SessionService())).ObtenerItemsAsync()).Single(i => i.Id == "41");

        Assert.Equal(TipoItem.Herramienta, pala.Tipo);
        Assert.Equal(EstadoItem.Mantenimiento, pala.Estado);
        Assert.Equal("Taller", pala.Almacen);
        Assert.Equal(new DateOnly(2026, 11, 9), pala.FechaAdquisicion);
        Assert.Equal(new DateOnly(2026, 8, 20), pala.FechaMantenimiento);
        Assert.Equal(350000m, pala.CostoAdquisicion);
        Assert.Equal(35000m, pala.CostoUnitarioAdquisicion);
    }

    [Theory]
    [InlineData("0.00", "10000.00", EstadoItem.Agotado)]
    [InlineData("8000.00", "10000.00", EstadoItem.BajoStock)]
    public async Task ObtenerItems_DeduceAgotadoYBajoStockDelDisponible(string stockUso, string minimo, EstadoItem esperado)
    {
        var json = $$"""[{"id":1,"nombre":"X","stockUso":"{{stockUso}}","stockReservado":"0","stockMinimo":"{{minimo}}","tipoInsumo":"OTRO","estado":"ACTIVO","categoriaId":1,"almacenId":7,"proveedorId":5}]""";
        var api = ApiCatalogos().Responder("GET insumos", HttpStatusCode.OK, json);

        var item = (await new ApiInventarioService(api.Cliente(new SessionService())).ObtenerItemsAsync()).Single();

        Assert.Equal(esperado, item.Estado);
    }

    [Fact]
    public async Task GuardarItem_Nuevo_HacePostConIdsDeCatalogoYSinStockReservado()
    {
        var api = ApiCatalogos().Responder("POST insumos", HttpStatusCode.Created, """{"id":42,"nombre":"Abono orgánico","tipoInsumo":"FERTILIZANTE","estado":"ACTIVO","categoriaId":1,"almacenId":7,"proveedorId":5}""");

        var guardado = await new ApiInventarioService(api.Cliente(new SessionService())).GuardarItemAsync(ItemNuevo());

        var campos = Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post));
        Assert.Equal("1", campos["categoriaId"]);
        Assert.Equal("7", campos["almacenId"]);
        Assert.Equal("5", campos["proveedorId"]);
        Assert.Equal("FERTILIZANTE", campos["tipoInsumo"]);
        Assert.Equal("ACTIVO", campos["estado"]);
        Assert.Equal("50000", campos["factorConversionUso"]);
        Assert.False(campos.ContainsKey("stockReservado"));
        Assert.False(campos.ContainsKey("stockUso"));
        Assert.Equal("42", guardado.Id);
    }

    [Fact]
    public async Task GuardarItem_Existente_HacePutEnSuRuta()
    {
        var api = ApiCatalogos().Responder("PUT insumos/40", HttpStatusCode.OK, """{"id":40,"nombre":"Abono orgánico","tipoInsumo":"FERTILIZANTE","estado":"INACTIVO","categoriaId":1,"almacenId":7,"proveedorId":5}""");

        var guardado = await new ApiInventarioService(api.Cliente(new SessionService()))
            .GuardarItemAsync(ItemNuevo() with { Id = "40", Estado = EstadoItem.Inactivo });

        Assert.Equal("INACTIVO", Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Put))["estado"]);
        Assert.Equal(EstadoItem.Inactivo, guardado.Estado);
    }

    [Theory]
    [InlineData(EstadoItem.Agotado, "ACTIVO")]
    [InlineData(EstadoItem.BajoStock, "ACTIVO")]
    [InlineData(EstadoItem.DeBaja, "DADO_DE_BAJA")]
    [InlineData(EstadoItem.Mantenimiento, "MANTENIMIENTO")]
    public async Task GuardarItem_EstadosDeducidosSeGuardanComoActivo(EstadoItem estado, string esperado)
    {
        var api = ApiCatalogos().Responder("PUT insumos/40", HttpStatusCode.OK, """{"id":40,"nombre":"X"}""");

        await new ApiInventarioService(api.Cliente(new SessionService())).GuardarItemAsync(ItemNuevo() with { Id = "40", Estado = estado });

        Assert.Equal(esperado, Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Put))["estado"]);
    }

    [Theory]
    [InlineData(TipoItem.Herramienta, "Herramienta manual", "HERRAMIENTA")]
    [InlineData(TipoItem.Activo, "Maquinaria", "MAQUINARIA")]
    [InlineData(TipoItem.Insumo, "Agroquímico", "PESTICIDA")]
    [InlineData(TipoItem.Insumo, "Semillas", "SEMILLA")]
    [InlineData(TipoItem.Insumo, "Protección", "OTRO")]
    public async Task GuardarItem_TipoDelBackendSaleDelTipoYLaCategoria(TipoItem tipo, string categoria, string esperado)
    {
        var categorias = $$"""[{"id":1,"nombre":"{{categoria}}","tipo":"Insumo"}]""";
        var api = ApiCatalogos()
            .Responder("GET categorias", HttpStatusCode.OK, categorias)
            .Responder("POST insumos", HttpStatusCode.Created, """{"id":1,"nombre":"X"}""");

        await new ApiInventarioService(api.Cliente(new SessionService())).GuardarItemAsync(ItemNuevo(categoria) with { Tipo = tipo });

        Assert.Equal(esperado, Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post))["tipoInsumo"]);
    }

    [Fact]
    public async Task GuardarItem_ProveedorNoRegistrado_ExplicaQueHacerYNoEnvia()
    {
        var api = ApiCatalogos();

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiInventarioService(api.Cliente(new SessionService())).GuardarItemAsync(ItemNuevo(proveedor: "Ferretería La Granja")));

        Assert.Contains("Ferretería La Granja", error.Message, StringComparison.Ordinal);
        Assert.Contains("Proveedores", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task GuardarItem_SinProveedor_PideElegirlo()
    {
        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiInventarioService(ApiCatalogos().Cliente(new SessionService())).GuardarItemAsync(ItemNuevo(proveedor: string.Empty)));

        Assert.Contains("proveedor", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ObtenerItem_IdDelPrototipo_DevuelveNullSinLlamar()
    {
        var api = ApiCatalogos();

        Assert.Null(await new ApiInventarioService(api.Cliente(new SessionService())).ObtenerItemAsync("in-1"));
        Assert.Empty(api.Solicitudes);
    }

    [Fact]
    public async Task EliminarItem_HaceDelete()
    {
        var api = new ApiFalsa().Responder("DELETE insumos/40", HttpStatusCode.OK);

        await new ApiInventarioService(api.Cliente(new SessionService())).EliminarItemAsync("40");

        Assert.Equal("insumos/40", api.Solicitudes.Single().Ruta);
    }

    // ── Catálogos ──

    [Fact]
    public async Task ObtenerCatalogo_CategoriasConTipoYAlmacenesConUbicacion()
    {
        var servicio = new ApiReservasInventarioService(ApiCatalogos().Cliente(new SessionService()));

        var categorias = await servicio.ObtenerCatalogoAsync(TipoCatalogo.Categoria);
        var almacenes = await servicio.ObtenerCatalogoAsync(TipoCatalogo.Almacen);

        Assert.Equal(new EntradaCatalogo("Herramienta manual", "Herramienta", string.Empty, "2"), categorias[1]);
        Assert.Equal(new EntradaCatalogo("Taller", "Patio", string.Empty, "8"), almacenes[1]);
    }

    [Fact]
    public async Task GuardarCatalogo_CreaActualizaYEliminaSegunLaDiferencia()
    {
        var api = ApiCatalogos()
            .Responder("POST almacenes", HttpStatusCode.Created, "{}")
            .Responder("PUT almacenes/7", HttpStatusCode.OK, "{}")
            .Responder("DELETE almacenes/8", HttpStatusCode.OK);
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));

        await servicio.GuardarCatalogoAsync(TipoCatalogo.Almacen,
        [
            new("Bodega principal", "Sede norte", string.Empty, "7"),
            new("Cuarto frío", "Bloque B", "Refrigerados"),
        ]);

        var post = api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post);
        Assert.Equal("Cuarto frío", Campos(post)["nombre"]);
        Assert.Equal("Bloque B", Campos(post)["ubicacion"]);
        Assert.Equal("Sede norte", Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Put))["ubicacion"]);
        Assert.Equal("almacenes/8", api.Solicitudes.Single(s => s.Metodo == HttpMethod.Delete).Ruta);
    }

    [Fact]
    public async Task GuardarCatalogo_SinCambios_NoEnviaNada()
    {
        var api = ApiCatalogos();
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));
        var actuales = await servicio.ObtenerCatalogoAsync(TipoCatalogo.Categoria);
        api.Solicitudes.Clear();

        await servicio.GuardarCatalogoAsync(TipoCatalogo.Categoria, actuales);

        Assert.All(api.Solicitudes, s => Assert.Equal(HttpMethod.Get, s.Metodo));
    }

    [Fact]
    public async Task GuardarCatalogo_CategoriaEditadaUsaPatchConTipo()
    {
        var api = ApiCatalogos().Responder("PATCH categorias/1", HttpStatusCode.OK, "{}");
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));

        await servicio.GuardarCatalogoAsync(TipoCatalogo.Categoria,
        [
            new("Fertilizantes", "Insumo", "Abonos", "1"),
            new("Herramienta manual", "Herramienta", string.Empty, "2"),
        ]);

        var patch = Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Patch));
        Assert.Equal("Fertilizantes", patch["nombre"]);
        Assert.Equal("Insumo", patch["tipo"]);
    }

    [Fact]
    public async Task GuardarCatalogo_AlmacenSinUbicacion_Falla()
    {
        var servicio = new ApiReservasInventarioService(ApiCatalogos().Cliente(new SessionService()));

        await Assert.ThrowsAsync<ServicioDatosException>(() =>
            servicio.GuardarCatalogoAsync(TipoCatalogo.Almacen, [new("Nuevo", string.Empty, string.Empty)]));
    }

    [Fact]
    public async Task GuardarCatalogo_ErrorDelServidor_LlegaComoServicioDatosException()
    {
        var api = ApiCatalogos().Responder("POST proveedores", HttpStatusCode.Conflict, """{"statusCode":409,"message":"El proveedor ya existe"}""");
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            servicio.GuardarCatalogoAsync(TipoCatalogo.Proveedor, [new("Agroinsumos del Huila", string.Empty, string.Empty, "5"), new("Otro", string.Empty, string.Empty)]));

        Assert.Contains("ya existe", error.Message, StringComparison.Ordinal);
    }

    // ── Reservas (de actividades) ──

    [Fact]
    public async Task ObtenerReservas_SoloActividadesAbiertasYSoloLasDeCadaActividad()
    {
        var api = ApiCatalogos()
            .Responder("GET insumos", HttpStatusCode.OK, Insumos)
            .Responder("GET actividades", HttpStatusCode.OK, """
                [{"id":3,"nombre":"Fertilización Lote 1","fecha":"2026-11-12","estado":"pendiente"},
                 {"id":4,"nombre":"Cosecha","fecha":"2026-10-01","estado":"completada"}]
                """)
            // El backend devuelve todas las reservas en la ruta de cada actividad: se filtran por actividadId.
            .Responder("GET actividades/3/insumos-reserva", HttpStatusCode.OK, """
                [{"id":1,"actividadId":3,"insumoId":40,"cantidadReservada":1500},
                 {"id":2,"actividadId":4,"insumoId":40,"cantidadReservada":900}]
                """)
            .Responder("GET actividades/3/responsables", HttpStatusCode.OK, """[{"actividadId":3,"usuarioId":2,"nombre":"Laura Gómez"}]""");
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));

        var reserva = Assert.Single(await servicio.ObtenerReservasInsumosAsync());

        Assert.Equal("Urea", reserva.Nombre);
        Assert.Equal(1500, reserva.Reservado);
        Assert.Equal("g", reserva.Unidad);
        Assert.Equal("Bodega principal", reserva.Almacen);
        Assert.Equal("Laura Gómez", reserva.Responsable);
        Assert.Equal(new DateOnly(2026, 11, 12), reserva.Fecha);
        Assert.Equal("Reservado", reserva.Estado);
        Assert.Equal(3600m, reserva.ValorReservado);
        Assert.Equal("3", reserva.ActividadId);
        Assert.Equal("40", reserva.ItemId);
        Assert.DoesNotContain(api.Solicitudes, s => s.Ruta.StartsWith("actividades/4", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OperacionesDeReserva_NoEnvianNada_LasHaceElBackendConLaActividad()
    {
        var api = new ApiFalsa();
        var servicio = new ApiReservasInventarioService(api.Cliente(new SessionService()));

        await servicio.ReservarAsync([], []);
        await servicio.LiberarActividadAsync("3");
        await servicio.CambiarEstadoActividadAsync("3", "Completada");

        Assert.Empty(api.Solicitudes);
    }

    // ── Movimientos ──

    [Fact]
    public async Task RegistrarMovimiento_TrasladoConAlmacenesPorId()
    {
        var api = ApiCatalogos().Responder("POST movimientos-insumos", HttpStatusCode.Created, "{}");

        await new ApiMovimientosInventarioService(api.Cliente(new SessionService())).RegistrarAsync(
            new MovimientoInventario("40", TipoMovimientoInventario.Traslado, 2, null, "Reubicación", "Bodega principal", "Taller"));

        var campos = Campos(api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post));
        Assert.Equal("40", campos["insumoId"]);
        Assert.Equal("TRASLADO", campos["tipo"]);
        Assert.Equal("2", campos["cantidadPresentacion"]);
        Assert.Equal("7", campos["almacenOrigenId"]);
        Assert.Equal("8", campos["almacenDestinoId"]);
        Assert.False(campos.ContainsKey("costoUnitarioPresentacion"));
        Assert.False(campos.ContainsKey("actividadId"));
    }

    [Fact]
    public async Task RegistrarMovimiento_SalidaSinStock_MuestraElMensajeDelBackend()
    {
        var api = ApiCatalogos().Responder("POST movimientos-insumos", HttpStatusCode.BadRequest,
            """{"statusCode":400,"message":"Stock disponible insuficiente","error":"Bad Request"}""");

        var error = await Assert.ThrowsAsync<ServicioDatosException>(() =>
            new ApiMovimientosInventarioService(api.Cliente(new SessionService())).RegistrarAsync(
                new MovimientoInventario("40", TipoMovimientoInventario.Salida, 99, null, string.Empty, "Bodega principal")));

        Assert.Contains("insuficiente", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ObtenerMovimientos_KardexConAlmacenesPorNombreDelMasRecienteAlMasAntiguo()
    {
        var api = ApiCatalogos().Responder("GET movimientos-insumos/insumo/40", HttpStatusCode.OK, """
            [{"id":1,"insumoId":40,"tipo":"ENTRADA","cantidadPresentacion":"4.00","cantidadUso":"200000.00","costoTotal":"480000.00",
              "descripcion":"Compra","almacenOrigenId":null,"almacenDestinoId":7,"createdAt":"2026-11-08T15:00:00.000Z"},
             {"id":2,"insumoId":40,"tipo":"SALIDA","cantidadPresentacion":"0.05","cantidadUso":"2500.00","costoTotal":"6000.00",
              "descripcion":null,"almacenOrigenId":7,"almacenDestinoId":null,"createdAt":"2026-11-10T15:00:00.000Z"}]
            """);

        var kardex = await new ApiMovimientosInventarioService(api.Cliente(new SessionService())).ObtenerMovimientosAsync("40");

        Assert.Equal(["2", "1"], kardex.Select(m => m.Id));
        Assert.Equal(TipoMovimientoInventario.Salida, kardex[0].Tipo);
        Assert.Equal("Bodega principal", kardex[0].AlmacenOrigen);
        Assert.Equal("Bodega principal", kardex[1].AlmacenDestino);
        Assert.Equal(480000m, kardex[1].CostoTotal);
    }

    [Fact]
    public async Task ObtenerMovimientos_IdDelPrototipo_ListaVaciaSinLlamar()
    {
        var api = new ApiFalsa();

        Assert.Empty(await new ApiMovimientosInventarioService(api.Cliente(new SessionService())).ObtenerMovimientosAsync("in-1"));
        Assert.Empty(api.Solicitudes);
    }
}
