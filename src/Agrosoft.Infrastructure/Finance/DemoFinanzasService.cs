using Agrosoft.Core.Finance;

namespace Agrosoft.Infrastructure.Finance;

/// <summary>
/// Transacciones y metas financieras SIMULADAS en memoria. La aplicación se registra con
/// <see cref="TransaccionesPrototipo"/> (MOCK_TRANSACCIONES de mock.ts); sin datos iniciales solo guarda las que
/// generan otros módulos (compras de Inventario, ventas, actividades).
/// Se reemplazará por la API cuando el backend exponga las finanzas.
/// </summary>
public sealed class DemoFinanzasService(IEnumerable<TransaccionFinanciera>? iniciales = null) : IFinanzasService
{
    private readonly Lock _candado = new();
    private readonly List<TransaccionFinanciera> _transacciones = iniciales?.ToList() ?? [];
    private readonly List<MetaProduccion> _metas = [MetaPancoger()];

    /// <summary>Las 11 transacciones de demostración del prototipo (del 1 al 9 de noviembre de 2026).</summary>
    public static IReadOnlyList<TransaccionFinanciera> TransaccionesPrototipo { get; } =
    [
        Tx("tx-001", 2026, 11, 9, 16, 42, TipoTransaccion.Ingreso, "Venta de cosecha", "Venta AGS-000128 · Restaurante El Fogón", 289000, "venta", "AGS-000128", "Laura Gómez"),
        Tx("tx-002", 2026, 11, 9, 11, 18, TipoTransaccion.Egreso, "Mano de obra y labores", "Desyerbe manual – Lote 1 · Fríjol", 118400, "actividad", "ACT-000092", "Andrés Ruiz"),
        Tx("tx-003", 2026, 11, 8, 15, 5, TipoTransaccion.Ingreso, "Venta de cosecha", "Venta AGS-000127 · Tienda La Cosecha", 216000, "venta", "AGS-000127", "Laura Gómez"),
        Tx("tx-004", 2026, 11, 8, 9, 40, TipoTransaccion.Egreso, "Control fitosanitario", "Control de gota – Lote 3 · Tomate", 37250, "actividad", "ACT-000089", "Diego Hernández"),
        Tx("tx-005", 2026, 11, 7, 14, 26, TipoTransaccion.Egreso, "Compra de insumos", "Abono orgánico compostado · 4 bultos", 168000, "compra", "MOV-000341", "Laura Gómez"),
        Tx("tx-006", 2026, 11, 6, 17, 10, TipoTransaccion.Ingreso, "Venta de cosecha", "Venta AGS-000126 · María Fernanda Ortiz", 52000, "venta", "AGS-000126", "Patricia Ruiz"),
        Tx("tx-007", 2026, 11, 5, 12, 22, TipoTransaccion.Ingreso, "Venta de cosecha", "Venta AGS-000125 · Cafetería del centro", 80000, "venta", "AGS-000125", "Laura Gómez"),
        Tx("tx-008", 2026, 11, 4, 10, 15, TipoTransaccion.Egreso, "Mantenimiento", "Mantenimiento de la guadaña", 45000, "manual", "—", "Administrador"),
        Tx("tx-009", 2026, 11, 3, 8, 30, TipoTransaccion.Egreso, "Transporte", "Transporte de cosecha a la plaza", 30000, "manual", "—", "Administrador"),
        Tx("tx-010", 2026, 11, 2, 13, 50, TipoTransaccion.Egreso, "Compra de insumos", "Herbicida orgánico · factura 1185", 216000, "compra", "MOV-000337", "Laura Gómez"),
        Tx("tx-011", 2026, 11, 1, 9, 5, TipoTransaccion.Ingreso, "Otros ingresos", "Reintegro de proveedor por devolución", 12000, "manual", "—", "Administrador"),
    ];

    public Task<IReadOnlyList<TransaccionFinanciera>> ObtenerTransaccionesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<TransaccionFinanciera>>(_transacciones.ToList());
        }
    }

    public Task<TransaccionFinanciera> RegistrarTransaccionAsync(TransaccionFinanciera transaccion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(transaccion.Id))
            {
                transaccion = transaccion with { Id = $"tx-{Guid.NewGuid():N}"[..11] };
            }

            // Las más recientes primero, como appendFinanceTransaction del prototipo.
            _transacciones.Insert(0, transaccion);
            return Task.FromResult(transaccion);
        }
    }

    public Task<IReadOnlyList<MetaProduccion>> ObtenerMetasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<MetaProduccion>>(_metas.ToList());
        }
    }

    public Task<OpcionesFinanzas> ObtenerOpcionesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(OpcionesFinanzas.Prototipo);

    public Task GuardarMetaAsync(MetaProduccion meta, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meta);
        lock (_candado)
        {
            _metas.RemoveAll(m => m.UnidadProductiva == meta.UnidadProductiva && m.Anio == meta.Anio);
            _metas.Insert(0, meta);
        }

        return Task.CompletedTask;
    }

    private static TransaccionFinanciera Tx(
        string id, int anio, int mes, int dia, int hora, int minuto, TipoTransaccion tipo, string categoria, string descripcion,
        decimal monto, string origen, string relacionado, string usuario) =>
        new(id, new DateTime(anio, mes, dia, hora, minuto, 0, DateTimeKind.Local), tipo, categoria, descripcion, monto, origen, relacionado, usuario);

    /// <summary>MOCK_METAS_PRODUCCION: Pancoger 2026, meta de $ 14.500.000.</summary>
    private static MetaProduccion MetaPancoger() => new(
        "meta-pancoger-2026", "Pancoger", 2026, 14500000, 85.8,
        [
            new("Ene", 1200000, 1200000, 8.3),
            new("Feb", 1050000, 2250000, 15.5),
            new("Mar", 980000, 3230000, 22.3),
            new("Abr", 1300000, 4530000, 31.2),
            new("May", 1420000, 5950000, 41.0),
            new("Jun", 1380000, 7330000, 50.6),
            new("Jul", 1150000, 8480000, 58.5),
            new("Ago", 1240000, 9720000, 67.0),
            new("Sep", 1310000, 11030000, 76.1),
            new("Oct", 1190000, 12220000, 84.3),
            new("Nov (al día 9)", 398000, 12618000, 87.0),
        ]);
}
