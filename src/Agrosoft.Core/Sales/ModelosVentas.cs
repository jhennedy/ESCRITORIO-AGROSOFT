using System.Text.RegularExpressions;
using Agrosoft.Core.Production;

namespace Agrosoft.Core.Sales;

public enum EstadoVenta
{
    Pagada,
    PagoParcial,
    PendientePago,
    Anulada,
}

/// <summary>Producto vendido de un lote de producción (LineaVenta de mock.ts).</summary>
public sealed record LineaVenta(
    string LoteId,
    string Producto,
    string LoteProduccion,
    string Cultivo,
    string Ubicacion,
    string Calidad,
    double Cantidad,
    decimal PrecioKg,
    decimal CostoKg)
{
    public decimal Total => (decimal)Cantidad * PrecioKg;
}

/// <summary>Pago por consignación o transferencia.</summary>
public sealed record PagoVenta(string Id, DateOnly Fecha, string Metodo, decimal Monto, string Moneda, string Referencia);

/// <summary>Quién, cuándo y por qué se anuló la venta.</summary>
public sealed record AnulacionVenta(string Motivo, DateTime Fecha, string Usuario);

/// <summary>Venta de cosechas con su factura y pagos (Venta de mock.ts).</summary>
public sealed record Venta(
    string Id,
    string Factura,
    string CosechaId,
    string Unidad,
    string Producto,
    double Cantidad,
    string UnidadMedida,
    decimal PrecioUnitario,
    decimal Total,
    string Cliente,
    string ClienteId,
    DateOnly Fecha,
    DateTime FechaHora,
    string Vendedor,
    EstadoVenta Estado,
    IReadOnlyList<LineaVenta> Lineas,
    decimal Subtotal,
    decimal Descuento,
    decimal Impuestos,
    decimal Pagado,
    decimal Costo,
    IReadOnlyList<PagoVenta> Pagos,
    AnulacionVenta? Anulacion = null,
    string? UnidadId = null,
    string? LoteId = null,
    string? SubloteId = null,
    string? CultivoId = null)
{
    public decimal Saldo => Math.Max(0, Total - Pagado);

    /// <summary>Vence 15 días después de la emisión.</summary>
    public DateOnly Vencimiento => Fecha.AddDays(15);
}

/// <summary>Comprador de la producción (ClienteComercial de mock.ts).</summary>
public sealed record ClienteComercial(
    string Id,
    string Nombre,
    string Identificacion,
    string TipoId,
    string Telefono,
    string Correo,
    string Direccion,
    string Notas,
    int Compras,
    decimal SaldoPendiente);

/// <summary>Ventas, pagos, anulaciones y clientes.</summary>
public interface IVentasService
{
    Task<IReadOnlyList<Venta>> ObtenerVentasAsync(CancellationToken cancellationToken = default);

    Task<Venta> GuardarVentaAsync(Venta venta, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClienteComercial>> ObtenerClientesAsync(CancellationToken cancellationToken = default);

    Task<ClienteComercial> GuardarClienteAsync(ClienteComercial cliente, CancellationToken cancellationToken = default);
}

/// <summary>Kg vendidos y disponibles de cada cosecha (harvestSales.ts).</summary>
public static partial class InventarioCosechas
{
    /// <summary>Corrige "cargamento" por "cargamanto" (normalizeHarvestName).</summary>
    public static string NormalizarNombre(string nombre) => Cargamento().Replace(nombre, "cargamanto");

    /// <summary>Kg vendidos de la cosecha en ventas no anuladas.</summary>
    public static double KgVendidos(string cosechaId, IEnumerable<Venta> ventas) =>
        ventas.Where(v => v.Estado != EstadoVenta.Anulada).SelectMany(v => v.Lineas).Where(l => l.LoteId == cosechaId).Sum(l => l.Cantidad);

    /// <summary>Kg que quedan para vender; las cosechas que no se miden en kg no se venden por kg.</summary>
    public static double KgDisponibles(Cosecha cosecha, IEnumerable<Venta> ventas) =>
        cosecha.UnidadMedida != "kg" ? 0 : Math.Max(0, cosecha.Cantidad - KgVendidos(cosecha.Id, ventas));

    [GeneratedRegex("cargamento", RegexOptions.IgnoreCase)]
    private static partial Regex Cargamento();
}
