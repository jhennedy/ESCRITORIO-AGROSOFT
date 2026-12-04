using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de Finanzas del backend NestJS. Contrato verificado contra comercial/transacciones_financieras (armarVistaTransaccion,
// CrearTransaccionFinancieraDto: tipo ∈ ingreso | egreso, categoria del catálogo CATEGORIAS_TRANSACCION; origen ∈ manual |
// venta | compra | actividad) y comercial/metas_produccion (avance(), DefinirMetaDto). Ver docs/api/finanzas.md.

/// <summary>Transacción de GET y POST /transacciones-financieras.</summary>
public sealed record TransaccionApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("categoria")] string? Categoria,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("monto")] decimal? Monto,
    [property: JsonPropertyName("origen")] string? Origen,
    [property: JsonPropertyName("referencia")] string? Referencia,
    [property: JsonPropertyName("usuario")] string? Usuario,
    [property: JsonPropertyName("actividadId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActividadId,
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("ventaId"), JsonConverter(typeof(StringOrNumberConverter))] string? VentaId);

/// <summary>Cuerpo de POST /transacciones-financieras (origen «manual»; el usuario sale del token).</summary>
public sealed record CrearTransaccionRequestDto(
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("categoria")] string Categoria,
    [property: JsonPropertyName("monto")] decimal Monto,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("fecha")] string Fecha,
    [property: JsonPropertyName("actividadId")] int? ActividadId,
    [property: JsonPropertyName("insumoId")] int? InsumoId,
    [property: JsonPropertyName("ventaId")] int? VentaId);

/// <summary>Meta con su avance de GET y POST /metas-produccion.</summary>
public sealed record MetaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("unidadProductivaId"), JsonConverter(typeof(StringOrNumberConverter))] string? UnidadProductivaId,
    [property: JsonPropertyName("anio")] int? Anio,
    [property: JsonPropertyName("metaAnual")] decimal? MetaAnual,
    [property: JsonPropertyName("esperadoFecha")] double? EsperadoFecha,
    [property: JsonPropertyName("ventasMensuales")] List<VentaMensualApiDto>? VentasMensuales);

public sealed record VentaMensualApiDto(
    [property: JsonPropertyName("mes")] int Mes,
    [property: JsonPropertyName("ventas")] decimal? Ventas,
    [property: JsonPropertyName("acumulado")] decimal? Acumulado,
    [property: JsonPropertyName("avance")] double? Avance);

/// <summary>Cuerpo de POST /metas-produccion: crea o actualiza la meta de esa unidad y año.</summary>
public sealed record DefinirMetaRequestDto(
    [property: JsonPropertyName("unidadProductivaId")] int UnidadProductivaId,
    [property: JsonPropertyName("anio")] int Anio,
    [property: JsonPropertyName("valorMeta")] decimal ValorMeta);
