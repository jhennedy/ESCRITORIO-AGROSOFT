using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de Producción del backend NestJS. Contrato verificado contra produccion/lote-produccion (CrearLoteProduccionDto,
// LoteProduccionOrmEntity; numéricos de PostgreSQL que pueden llegar como texto; calidad ∈ excelente | buena | regular | baja)
// y catalogos/productos_agro. Ver docs/api/produccion.md.

/// <summary>Lote de producción (cosecha) tal como lo devuelven GET, POST y PATCH /lotes-produccion.</summary>
public sealed record LoteProduccionApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("productoAgroId"), JsonConverter(typeof(StringOrNumberConverter))] string? ProductoAgroId,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("subLoteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubLoteId,
    [property: JsonPropertyName("calidad")] string? Calidad,
    [property: JsonPropertyName("fechaCosecha")] string? FechaCosecha,
    [property: JsonPropertyName("responsable")] string? Responsable,
    [property: JsonPropertyName("observaciones")] string? Observaciones,
    [property: JsonPropertyName("cantidadKg")] double? CantidadKg,
    [property: JsonPropertyName("stockDisponibleKg")] double? StockDisponibleKg,
    [property: JsonPropertyName("costoUnitarioKg")] decimal? CostoUnitarioKg,
    [property: JsonPropertyName("costoTotal")] decimal? CostoTotal,
    [property: JsonPropertyName("precioSugeridoKg")] decimal? PrecioSugeridoKg,
    [property: JsonPropertyName("unidadMedida")] string? UnidadMedida = null);

/// <summary>Cuerpo de POST y PATCH /lotes-produccion. Los nulos no se envían.</summary>
public sealed record GuardarLoteProduccionRequestDto(
    [property: JsonPropertyName("cultivoId")] int? CultivoId = null,
    [property: JsonPropertyName("productoAgroId")] int? ProductoAgroId = null,
    [property: JsonPropertyName("cantidadKg")] double? CantidadKg = null,
    [property: JsonPropertyName("unidadMedida")] string? UnidadMedida = null,
    [property: JsonPropertyName("calidad")] string? Calidad = null,
    [property: JsonPropertyName("fechaCosecha")] string? FechaCosecha = null,
    [property: JsonPropertyName("responsable")] string? Responsable = null,
    [property: JsonPropertyName("observaciones")] string? Observaciones = null);

/// <summary>Producto del catálogo de GET y POST /productos_agro.</summary>
public sealed record ProductoAgroApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("unidadBase")] string? UnidadBase);

/// <summary>Cuerpo de POST /productos_agro.</summary>
public sealed record CrearProductoAgroRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("unidadBase")] string UnidadBase,
    [property: JsonPropertyName("descripcion")] string Descripcion);
