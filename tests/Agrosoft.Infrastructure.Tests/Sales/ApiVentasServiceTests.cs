using System.Net;
using System.Text.Json;
using Agrosoft.Core.Sales;
using Agrosoft.Infrastructure.Sales;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;

namespace Agrosoft.Infrastructure.Tests.Sales;

/// <summary>Ventas y clientes contra comercial/ventas e identidad/clientes.</summary>
public class ApiVentasServiceTests
{
    private const string Venta5 = """
        {"id":5,"fecha":"2026-11-03T15:00:00.000Z","clienteId":4,"cliente":"Cafetería","vendedor":"Ana Pérez",
         "subtotal":238000,"descuento":0,"impuestos":0,"total":238000,"estado":"pago_parcial","pagado":100000,"saldo":138000,
         "costo":150500,"utilidad":87500,
         "detalles":[{"id":1,"loteProduccionId":12,"cultivoId":2,"producto":"Fríjol cargamento","cantidadKg":35,"precioUnitarioKg":6800,
                      "precioTotal":238000,"costoUnitarioKg":4300,"costoTotal":150500}],
         "pagos":[{"id":1,"fecha":"2026-11-03T16:00:00.000Z","metodo":"Transferencia","monto":100000,"moneda":"COP","referencia":null}],
         "factura":{"numero":"000005","prefijo":"AGS","fechaEmision":"2026-11-03","vencimiento":"2026-11-18","codigoPublico":"x"},
         "anulacion":null}
        """;

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("GET ventas", HttpStatusCode.OK, $"[{Venta5}]")
        .Responder("GET ventas/5", HttpStatusCode.OK, Venta5)
        .Responder("POST ventas", HttpStatusCode.Created, Venta5)
        .Responder("POST ventas/5/pagos", HttpStatusCode.Created, Venta5.Replace("\"pago_parcial\"", "\"pagada\""))
        .Responder("POST ventas/5/anular", HttpStatusCode.Created, Venta5.Replace("\"pago_parcial\"", "\"anulada\"")
            .Replace("\"anulacion\":null", "\"anulacion\":{\"motivo\":\"Error\",\"fecha\":\"2026-11-04T10:00:00.000Z\",\"usuarioId\":1}"))
        .Responder("GET lotes-produccion", HttpStatusCode.OK, """[{"id":12,"cultivoId":2,"loteId":10,"subLoteId":20,"calidad":"excelente","cantidadKg":120,"stockDisponibleKg":85}]""")
        .Responder("GET lotes", HttpStatusCode.OK, """[{"id":10,"nombre":"Lote 1","unidad_productiva_id":3}]""")
        .Responder("GET unidades-productivas", HttpStatusCode.OK, """[{"id":3,"nombre":"Pancoger"}]""")
        .Responder("GET usuarios", HttpStatusCode.OK, """[{"id":1,"nombre":"Ana","apellido":"Pérez","estado":"activo"}]""")
        .Responder("GET clientes", HttpStatusCode.OK, """[{"id":4,"nombre":"Cafetería","identificacion":"900123-4","telefono":"300","email":"c@x.co","direccion":null,"notas":null,"tipoIdentificacion":null}]""")
        .Responder("POST clientes", HttpStatusCode.Created, """{"id":6,"nombre":"Nuevo"}""")
        .Responder("PATCH clientes/4", HttpStatusCode.OK, """{"id":4,"nombre":"Cafetería"}""");

    private static ApiVentasService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    [Fact]
    public async Task Mapea_la_venta_con_factura_lineas_y_pagos()
    {
        var v = Assert.Single(await Servicio(ApiBase()).ObtenerVentasAsync());

        Assert.Equal(("5", "AGS-000005", "12", "Pancoger", "Fríjol cargamanto"), (v.Id, v.Factura, v.CosechaId, v.Unidad, v.Producto));
        Assert.Equal((EstadoVenta.PagoParcial, 238000m, 100000m, 150500m, 138000m), (v.Estado, v.Total, v.Pagado, v.Costo, v.Saldo));
        Assert.Equal(("4", "Cafetería", "Ana Pérez"), (v.ClienteId, v.Cliente, v.Vendedor));
        var linea = Assert.Single(v.Lineas);
        Assert.Equal(("Primera", 35d, 6800m, 4300m), (linea.Calidad, linea.Cantidad, linea.PrecioKg, linea.CostoKg));
        Assert.Equal("Sin referencia", Assert.Single(v.Pagos).Referencia);
        Assert.Equal(("3", "10", "20", "2"), (v.UnidadId, v.LoteId, v.SubloteId, v.CultivoId));
    }

    [Fact]
    public async Task Registra_la_venta_y_devuelve_el_id_del_servidor()
    {
        var api = ApiBase();
        var linea = new LineaVenta("12", "Fríjol", "12", "Fríjol", "Pancoger", "Primera", 35, 6800, 0);
        var nueva = new Venta("v-124", "AGS-000124", "12", "Pancoger", "Fríjol", 35, "kg", 6800, 238000, "Cafetería", "4",
            new DateOnly(2026, 11, 3), new DateTime(2026, 11, 3, 10, 0, 0), "Ana", EstadoVenta.PendientePago, [linea], 238000, 0, 0, 0, 0, []);

        var guardada = await Servicio(api).GuardarVentaAsync(nueva);

        var cuerpo = Cuerpo(api, "POST", "ventas");
        Assert.Equal(4, cuerpo.GetProperty("clienteId").GetInt32());
        Assert.StartsWith("2026-11-03T10:00:00", cuerpo.GetProperty("fecha").GetString());
        var detalle = cuerpo.GetProperty("detalles")[0];
        Assert.Equal((12, 35d, 6800m), (detalle.GetProperty("loteProduccionId").GetInt32(), detalle.GetProperty("cantidadKg").GetDouble(), detalle.GetProperty("precioUnitarioKg").GetDecimal()));
        Assert.False(cuerpo.TryGetProperty("descuento", out _));
        Assert.Equal("5", guardada.Id);
    }

    [Fact]
    public async Task Un_pago_nuevo_se_registra_aparte()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var v = Assert.Single(await servicio.ObtenerVentasAsync());
        var pago = new PagoVenta("p-1", new DateOnly(2026, 11, 4), "Consignación", 138000, "COP", "Sin referencia");

        var guardada = await servicio.GuardarVentaAsync(v with { Pagos = [.. v.Pagos, pago], Estado = EstadoVenta.Pagada });

        var cuerpo = Cuerpo(api, "POST", "ventas/5/pagos");
        Assert.Equal(("Consignación", 138000m), (cuerpo.GetProperty("metodo").GetString(), cuerpo.GetProperty("monto").GetDecimal()));
        Assert.False(cuerpo.TryGetProperty("referencia", out _));
        Assert.Equal(EstadoVenta.Pagada, guardada.Estado);
        Assert.DoesNotContain(api.Solicitudes, s => s.Ruta == "ventas/5/anular");
    }

    [Fact]
    public async Task Anular_envia_el_motivo()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var v = Assert.Single(await servicio.ObtenerVentasAsync());

        var anulada = await servicio.GuardarVentaAsync(v with { Estado = EstadoVenta.Anulada, Anulacion = new AnulacionVenta(" Error ", DateTime.Now, "Ana") });

        Assert.Equal("Error", Cuerpo(api, "POST", "ventas/5/anular").GetProperty("motivo").GetString());
        Assert.Equal((EstadoVenta.Anulada, "Error", "Ana Pérez"), (anulada.Estado, anulada.Anulacion!.Motivo, anulada.Anulacion.Usuario));
    }

    [Fact]
    public async Task Clientes_con_compras_y_saldo()
    {
        var c = Assert.Single(await Servicio(ApiBase()).ObtenerClientesAsync());
        Assert.Equal(("4", "NIT", "c@x.co", 1, 138000m), (c.Id, c.TipoId, c.Correo, c.Compras, c.SaldoPendiente));
    }

    [Fact]
    public async Task Crea_y_edita_clientes()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var nuevo = new ClienteComercial(string.Empty, " Nuevo ", "123", "CC", "", "n@x.co", "", "", 0, 0);

        Assert.Equal("6", (await servicio.GuardarClienteAsync(nuevo)).Id);
        var cuerpo = Cuerpo(api, "POST", "clientes");
        Assert.Equal(("Nuevo", "CC", "n@x.co"), (cuerpo.GetProperty("nombre").GetString(), cuerpo.GetProperty("tipoIdentificacion").GetString(), cuerpo.GetProperty("email").GetString()));
        Assert.False(cuerpo.TryGetProperty("telefono", out _));

        await servicio.GuardarClienteAsync(nuevo with { Id = "4" });
        Assert.Contains(api.Solicitudes, s => s.Metodo.Method == "PATCH" && s.Ruta == "clientes/4");
    }
}
