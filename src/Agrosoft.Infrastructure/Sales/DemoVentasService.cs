using Agrosoft.Core.Sales;

namespace Agrosoft.Infrastructure.Sales;

/// <summary>
/// Ventas y clientes SIMULADOS en memoria con MOCK_VENTAS y MOCK_CLIENTES_COMERCIALES de mock.ts.
/// Se reemplazará por la API comercial.
/// </summary>
public sealed class DemoVentasService : IVentasService
{
    private const string Fogon = "Restaurante El Fogón";
    private const string Cafeteria = "Cafetería del centro de formación";

    private readonly Lock _candado = new();

    private readonly List<Venta> _ventas =
    [
        V("v-124", "AGS-000124", "LP-012", "Pancoger · Lote 1", "Fríjol cargamanto", 35, 6800, 238000, Cafeteria, "cl-4", 2026, 11, 3, 9, 10, "Laura Gómez",
            EstadoVenta.Pagada, L("LP-012", "Fríjol cargamanto", "Fríjol", "Pancoger · Lote 1", "Primera", 35, 6800, 4300), 238000, 0, 238000, 150500,
            [new("p-124", new DateOnly(2026, 11, 3), "Consignación", 238000, "COP", "CON-441290")], "1", "lot-1", "sub-1a", "crop-1"),
        V("v-125", "AGS-000125", "LP-014", "Pancoger · Lote 2", "Maíz amarillo", 25, 3600, 80000, Cafeteria, "cl-4", 2026, 11, 5, 10, 20, "Laura Gómez",
            EstadoVenta.PendientePago, L("LP-014", "Maíz amarillo", "Maíz", "Pancoger · Lote 2", "Primera", 25, 3600, 2100), 90000, 10000, 0, 52500,
            [], "1", "lot-1", "sub-1b", "crop-2"),
        V("v-126", "AGS-000126", "LP-016", "Hortalizas · Lote 3", "Tomate chonto", 20, 2900, 52000, "María Fernanda Ortiz", "cl-3", 2026, 11, 6, 14, 15, "Patricia Ruiz",
            EstadoVenta.PendientePago, L("LP-016", "Tomate chonto", "Tomate", "Hortalizas · Lote 3", "Segunda", 20, 2900, 2350), 58000, 6000, 0, 47000,
            [], "3"),
        V("v-127", "AGS-000127", "LP-014", "Pancoger · Lote 2", "Maíz amarillo", 60, 3600, 216000, "Tienda La Cosecha", "cl-2", 2026, 11, 8, 15, 5, "Laura Gómez",
            EstadoVenta.Pagada, L("LP-014", "Maíz amarillo", "Maíz", "Pancoger · Lote 2", "Primera", 60, 3600, 2100), 216000, 0, 216000, 126000,
            [new("p-127", new DateOnly(2026, 11, 8), "Transferencia", 216000, "COP", "TRF-772104")], "1", "lot-1", "sub-1b", "crop-2"),
        V("v-128", "AGS-000128", "LP-015", "Hortalizas · Lote 3", "Tomate chonto", 70, 4200, 289000, Fogon, "cl-1", 2026, 11, 9, 16, 42, "Laura Gómez",
            EstadoVenta.PagoParcial, L("LP-015", "Tomate chonto", "Tomate", "Hortalizas · Lote 3", "Primera", 70, 4200, 2350), 294000, 5000, 150000, 164500,
            [new("p-128", new DateOnly(2026, 11, 9), "Transferencia", 150000, "COP", "TRF-884512")], "3"),
    ];

    private readonly List<ClienteComercial> _clientes =
    [
        new("cl-1", Fogon, "900.123.456-7", "NIT", "310 555 0182", "compras@elfogon.co", "Calle 8 # 12-40, Pitalito", "Entrega en la mañana.", 5, 139000),
        new("cl-2", "Tienda La Cosecha", "901.445.221-3", "NIT", "312 420 1190", "pedidos@lacosecha.co", "Carrera 4 # 9-18", string.Empty, 4, 0),
        new("cl-3", "María Fernanda Ortiz", "1.075.000.111", "CC", "315 883 2201", "maria.ortiz@email.co", "Vereda El Carmen", "Compradora frecuente.", 3, 52000),
        new("cl-4", Cafeteria, "891.180.001-7", "NIT", "608 836 2100", "cafeteria@sena.edu.co", "Centro de formación SENA", string.Empty, 7, 80000),
    ];

    public Task<IReadOnlyList<Venta>> ObtenerVentasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Venta>>(_ventas.ToList());
        }
    }

    public Task<Venta> GuardarVentaAsync(Venta venta, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(venta);
        lock (_candado)
        {
            var indice = _ventas.FindIndex(v => v.Id == venta.Id);
            if (indice >= 0)
            {
                _ventas[indice] = venta;
            }
            else
            {
                _ventas.Insert(0, venta);
            }

            return Task.FromResult(venta);
        }
    }

    public Task<IReadOnlyList<ClienteComercial>> ObtenerClientesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ClienteComercial>>(_clientes.ToList());
        }
    }

    public Task<ClienteComercial> GuardarClienteAsync(ClienteComercial cliente, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(cliente.Id))
            {
                cliente = cliente with { Id = $"cl-{Guid.NewGuid():N}"[..11] };
            }

            _clientes.RemoveAll(c => c.Id == cliente.Id);
            _clientes.Add(cliente);
            return Task.FromResult(cliente);
        }
    }

    private static LineaVenta L(string lote, string producto, string cultivo, string ubicacion, string calidad, double cantidad, decimal precio, decimal costo) =>
        new(lote, producto, lote, cultivo, ubicacion, calidad, cantidad, precio, costo);

    private static Venta V(
        string id, string factura, string cosecha, string unidad, string producto, double cantidad, decimal precio, decimal total,
        string cliente, string clienteId, int anio, int mes, int dia, int hora, int minuto, string vendedor, EstadoVenta estado, LineaVenta linea,
        decimal subtotal, decimal descuento, decimal pagado, decimal costo, IReadOnlyList<PagoVenta> pagos,
        string? unidadId = null, string? loteId = null, string? subloteId = null, string? cultivoId = null) =>
        new(id, factura, cosecha, unidad, producto, cantidad, "kg", precio, total, cliente, clienteId, new DateOnly(anio, mes, dia),
            new DateTime(anio, mes, dia, hora, minuto, 0, DateTimeKind.Local), vendedor, estado, [linea], subtotal, descuento, 0, pagado, costo, pagos,
            null, unidadId, loteId, subloteId, cultivoId);
}
