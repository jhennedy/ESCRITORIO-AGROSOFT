using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de Ventas y Clientes del backend NestJS. Contrato verificado contra comercial/ventas (armarVistaVenta, CrearVentaDto,
// RegistrarPagoDto con metodo ∈ Transferencia | Consignación, AnularVentaDto; estado ∈ pendiente_pago | pago_parcial |
// pagada | anulada) e identidad/clientes (CreateClienteDto, tipoIdentificacion ∈ NIT | CC). Ver docs/api/ventas.md.

/// <summary>Venta tal como la devuelven GET /ventas, GET /ventas/:id, POST /ventas, :id/pagos y :id/anular.</summary>
public sealed record VentaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("clienteId"), JsonConverter(typeof(StringOrNumberConverter))] string? ClienteId,
    [property: JsonPropertyName("cliente")] string? Cliente,
    [property: JsonPropertyName("vendedor")] string? Vendedor,
    [property: JsonPropertyName("subtotal")] decimal? Subtotal,
    [property: JsonPropertyName("descuento")] decimal? Descuento,
    [property: JsonPropertyName("impuestos")] decimal? Impuestos,
    [property: JsonPropertyName("total")] decimal? Total,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("pagado")] decimal? Pagado,
    [property: JsonPropertyName("costo")] decimal? Costo,
    [property: JsonPropertyName("detalles")] List<DetalleVentaApiDto>? Detalles,
    [property: JsonPropertyName("pagos")] List<PagoVentaApiDto>? Pagos,
    [property: JsonPropertyName("factura")] FacturaVentaApiDto? Factura,
    [property: JsonPropertyName("anulacion")] AnulacionVentaApiDto? Anulacion);

public sealed record DetalleVentaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("loteProduccionId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteProduccionId,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("producto")] string? Producto,
    [property: JsonPropertyName("cantidadKg")] double? CantidadKg,
    [property: JsonPropertyName("precioUnitarioKg")] decimal? PrecioUnitarioKg,
    [property: JsonPropertyName("costoUnitarioKg")] decimal? CostoUnitarioKg);

public sealed record PagoVentaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("metodo")] string? Metodo,
    [property: JsonPropertyName("monto")] decimal? Monto,
    [property: JsonPropertyName("moneda")] string? Moneda,
    [property: JsonPropertyName("referencia")] string? Referencia);

public sealed record FacturaVentaApiDto(
    [property: JsonPropertyName("numero")] string? Numero,
    [property: JsonPropertyName("prefijo")] string? Prefijo);

public sealed record AnulacionVentaApiDto(
    [property: JsonPropertyName("motivo")] string? Motivo,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("usuarioId"), JsonConverter(typeof(StringOrNumberConverter))] string? UsuarioId);

/// <summary>Cuerpo de POST /ventas. El servidor calcula subtotal, total, costo y estado.</summary>
public sealed record CrearVentaRequestDto(
    [property: JsonPropertyName("fecha")] string Fecha,
    [property: JsonPropertyName("clienteId")] int ClienteId,
    [property: JsonPropertyName("descuento")] decimal? Descuento,
    [property: JsonPropertyName("impuestos")] decimal? Impuestos,
    [property: JsonPropertyName("detalles")] List<LineaVentaRequestDto> Detalles);

public sealed record LineaVentaRequestDto(
    [property: JsonPropertyName("loteProduccionId")] int LoteProduccionId,
    [property: JsonPropertyName("cantidadKg")] double CantidadKg,
    [property: JsonPropertyName("precioUnitarioKg")] decimal PrecioUnitarioKg);

/// <summary>Cuerpo de POST /ventas/:id/pagos.</summary>
public sealed record RegistrarPagoRequestDto(
    [property: JsonPropertyName("metodo")] string Metodo,
    [property: JsonPropertyName("monto")] decimal Monto,
    [property: JsonPropertyName("referencia")] string? Referencia);

/// <summary>Cuerpo de POST /ventas/:id/anular.</summary>
public sealed record AnularVentaRequestDto([property: JsonPropertyName("motivo")] string Motivo);

/// <summary>Cliente de GET, POST y PATCH /clientes.</summary>
public sealed record ClienteApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("identificacion"), JsonConverter(typeof(StringOrNumberConverter))] string? Identificacion,
    [property: JsonPropertyName("telefono"), JsonConverter(typeof(StringOrNumberConverter))] string? Telefono,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("direccion")] string? Direccion,
    [property: JsonPropertyName("notas")] string? Notas,
    [property: JsonPropertyName("tipoIdentificacion")] string? TipoIdentificacion);

/// <summary>Cuerpo de POST y PATCH /clientes. Los nulos no se envían.</summary>
public sealed record GuardarClienteRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("tipoIdentificacion")] string? TipoIdentificacion,
    [property: JsonPropertyName("identificacion")] string? Identificacion,
    [property: JsonPropertyName("telefono")] string? Telefono,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("direccion")] string? Direccion,
    [property: JsonPropertyName("notas")] string? Notas);
