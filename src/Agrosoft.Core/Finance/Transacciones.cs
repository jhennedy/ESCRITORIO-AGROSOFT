namespace Agrosoft.Core.Finance;

/// <summary>Ingreso o egreso.</summary>
public enum TipoTransaccion
{
    Ingreso,
    Egreso,
}

/// <summary>
/// Movimiento de dinero (FinanceTransaction de Finanzas.tsx). Otros módulos lo generan automáticamente,
/// por ejemplo la compra de un insumo o herramienta en Inventario (origen "compra").
/// </summary>
public sealed record TransaccionFinanciera(
    string Id,
    DateTime FechaHora,
    TipoTransaccion Tipo,
    string Categoria,
    string Descripcion,
    decimal Monto,
    string Origen,
    string Relacionado,
    string Usuario);

/// <summary>Ventas de un mes frente a la meta (ventasMensuales de MetaProduccion).</summary>
public sealed record VentaMensual(string Mes, decimal Ventas, decimal Acumulado, double Avance);

/// <summary>Meta anual en pesos de una unidad productiva (MetaProduccion de mock.ts).</summary>
public sealed record MetaProduccion(
    string Id,
    string UnidadProductiva,
    int Anio,
    decimal MetaAnual,
    double EsperadoFecha,
    IReadOnlyList<VentaMensual> VentasMensuales);

/// <summary>
/// Listas de los formularios de Finanzas: actividades ("ACT-000092 · Desyerbe manual"), insumos y ventas (factura) que
/// se pueden relacionar con una transacción manual, y unidades productivas de las metas. Las tres primeras empiezan con
/// "Ninguna"/"Ninguno". En modo simulado son las del prototipo; en modo API, las del servidor.
/// </summary>
public sealed record OpcionesFinanzas(
    IReadOnlyList<string> Actividades,
    IReadOnlyList<string> Insumos,
    IReadOnlyList<string> Ventas,
    IReadOnlyList<string> Unidades)
{
    public const string Ninguna = "Ninguna";
    public const string Ninguno = "Ninguno";

    public static OpcionesFinanzas Prototipo { get; } = new(
        [Ninguna, "ACT-000092 · Desyerbe manual", "ACT-000089 · Control de gota"],
        [Ninguno, "Abono orgánico compostado", "Herbicida orgánico"],
        [Ninguna, "AGS-000128", "AGS-000127"],
        ["Pancoger", "Hortalizas", "Frutales"]);
}

/// <summary>Transacciones y metas del módulo Finanzas.</summary>
public interface IFinanzasService
{
    Task<IReadOnlyList<TransaccionFinanciera>> ObtenerTransaccionesAsync(CancellationToken cancellationToken = default);

    Task<TransaccionFinanciera> RegistrarTransaccionAsync(TransaccionFinanciera transaccion, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MetaProduccion>> ObtenerMetasAsync(CancellationToken cancellationToken = default);

    Task GuardarMetaAsync(MetaProduccion meta, CancellationToken cancellationToken = default);

    Task<OpcionesFinanzas> ObtenerOpcionesAsync(CancellationToken cancellationToken = default);
}
