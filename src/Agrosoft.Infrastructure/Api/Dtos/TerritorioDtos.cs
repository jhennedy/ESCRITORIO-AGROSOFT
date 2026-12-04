using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs del módulo Territorio del backend NestJS. Contrato verificado contra:
// - territorio/unidades_productivas: CrearUnidadProductivaDto (estado ∈ activa | inactiva | en_seguimiento | en_riesgo),
//   UnidadProductivaOrmEntity (snake_case: responsable_id, created_at).
// - territorio/lotes y territorio/sublotes: CrearLoteDto / CrearSubloteDto (coordenadas [{ lat, lng }], mínimo 3),
//   LoteOrmEntity / SubloteOrmEntity (geom = GeoJSON Polygon [lng, lat], centroide = GeoJSON Point; areaM2 y areaHa
//   son numeric de PostgreSQL y llegan como texto).
// - produccion/cultivo: CrearCultivoDto / CultivoOrmEntity (camelCase: nombreCultivo, loteId, fechaSiembra "yyyy-MM-dd").
// Ver docs/api/territorio.md.

/// <summary>GeoJSON Polygon: coordinates[anillo][punto] = [lng, lat]. El anillo exterior viene cerrado.</summary>
public sealed record PoligonoGeoJsonDto(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("coordinates")] List<List<List<double>>>? Coordinates);

/// <summary>GeoJSON Point: coordinates = [lng, lat].</summary>
public sealed record PuntoGeoJsonDto(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("coordinates")] List<double>? Coordinates);

/// <summary>Punto que esperan CrearLoteDto y CrearSubloteDto (CoordenadaDto del backend).</summary>
public sealed record CoordenadaDto(
    [property: JsonPropertyName("lat")] double Lat,
    [property: JsonPropertyName("lng")] double Lng);

/// <summary>Unidad productiva tal como la devuelven GET, POST y PATCH /unidades-productivas.</summary>
public sealed record UnidadProductivaDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("responsable_id"), JsonConverter(typeof(StringOrNumberConverter))] string? ResponsableId,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("created_at")] string? CreatedAt);

/// <summary>Cuerpo de POST y PATCH /unidades-productivas. Los nulos no se envían.</summary>
public sealed record GuardarUnidadProductivaRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("responsable_id")] int? ResponsableId,
    [property: JsonPropertyName("estado")] string Estado);

/// <summary>Lote tal como lo devuelven GET, POST y PATCH /lotes.</summary>
public sealed record LoteApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("unidad_productiva_id"), JsonConverter(typeof(StringOrNumberConverter))] string? UnidadProductivaId,
    [property: JsonPropertyName("geom")] PoligonoGeoJsonDto? Geom,
    [property: JsonPropertyName("areaM2")] double? AreaM2,
    [property: JsonPropertyName("centroide")] PuntoGeoJsonDto? Centroide,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("estado")] string? Estado);

/// <summary>Cuerpo de POST y PATCH /lotes.</summary>
public sealed record GuardarLoteRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("unidad_productiva_id")] int UnidadProductivaId,
    [property: JsonPropertyName("coordenadas")] IReadOnlyList<CoordenadaDto> Coordenadas,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("estado")] string Estado);

/// <summary>Sublote tal como lo devuelven GET, POST y PATCH /sublotes.</summary>
public sealed record SubloteApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("lote_id"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("geom")] PoligonoGeoJsonDto? Geom,
    [property: JsonPropertyName("areaM2")] double? AreaM2,
    [property: JsonPropertyName("centroide")] PuntoGeoJsonDto? Centroide,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("estado")] string? Estado);

/// <summary>Cuerpo de POST y PATCH /sublotes. En CrearSubloteDto la descripción es obligatoria (puede ir vacía).</summary>
public sealed record GuardarSubloteRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("lote_id")] int LoteId,
    [property: JsonPropertyName("coordenadas")] IReadOnlyList<CoordenadaDto> Coordenadas,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("estado")] string Estado);

/// <summary>Cultivo tal como lo devuelven GET, POST y PATCH /cultivos.</summary>
public sealed record CultivoApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombreCultivo")] string? NombreCultivo,
    [property: JsonPropertyName("tipoCultivo")] string? TipoCultivo,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("subloteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubloteId,
    [property: JsonPropertyName("encargadoId"), JsonConverter(typeof(StringOrNumberConverter))] string? EncargadoId,
    [property: JsonPropertyName("imgCultivo")] string? ImgCultivo,
    [property: JsonPropertyName("fechaSiembra")] string? FechaSiembra,
    [property: JsonPropertyName("fechaFinalizacion")] string? FechaFinalizacion,
    [property: JsonPropertyName("costoTotal")] decimal? CostoTotal,
    [property: JsonPropertyName("estado")] string? Estado);

/// <summary>
/// Cuerpo de POST y PATCH /cultivos. Los nulos no se envían (imgCultivo nunca se envía desde el escritorio),
/// salvo fechaFinalizacion: al reabrir un cultivo hay que mandar <c>null</c> explícito para que el servidor la borre.
/// </summary>
public sealed record GuardarCultivoRequestDto(
    [property: JsonPropertyName("nombreCultivo")] string NombreCultivo,
    [property: JsonPropertyName("tipoCultivo")] string TipoCultivo,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("loteId")] int LoteId,
    [property: JsonPropertyName("subloteId")] int? SubloteId,
    [property: JsonPropertyName("encargadoId")] int? EncargadoId,
    [property: JsonPropertyName("fechaSiembra")] string FechaSiembra,
    [property: JsonPropertyName("fechaFinalizacion"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FechaFinalizacion,
    [property: JsonPropertyName("costoTotal")] decimal? CostoTotal,
    [property: JsonPropertyName("estado")] string Estado);
