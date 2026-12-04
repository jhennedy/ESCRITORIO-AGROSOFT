using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs del control fitosanitario del backend NestJS. Contrato verificado contra produccion/control_fitosanitario:
// - vistaContingencia(): camelCase, gravedad ∈ baja | media | alta | critica, estado ∈ activa | en_seguimiento | resuelta | cerrada.
// - vistaTratamiento(): estado ∈ programado | en_ejecucion | seguimiento | finalizado, aprobacion ∈ pendiente | aprobado | rechazado.
// - CrearContingenciaDto / CrearTratamientoDto / DecidirAprobacionDto (forbidNonWhitelisted: los nulos no se envían).
// Ver docs/api/fitosanitario.md.

/// <summary>Contingencia tal como la devuelven GET, POST y PATCH /contingencias.</summary>
public sealed record ContingenciaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("cultivo")] string? Cultivo,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("lote")] string? Lote,
    [property: JsonPropertyName("subLoteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubLoteId,
    [property: JsonPropertyName("sublote")] string? Sublote,
    [property: JsonPropertyName("unidadProductivaId"), JsonConverter(typeof(StringOrNumberConverter))] string? UnidadProductivaId,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("zona")] string? Zona,
    [property: JsonPropertyName("fecha")] string? Fecha,
    [property: JsonPropertyName("gravedad")] string? Gravedad,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("totalEvidencias")] int? TotalEvidencias,
    [property: JsonPropertyName("registradoPor")] string? RegistradoPor);

/// <summary>Cuerpo de POST y PATCH /contingencias.</summary>
public sealed record GuardarContingenciaRequestDto(
    [property: JsonPropertyName("nombre")] string? Nombre = null,
    [property: JsonPropertyName("tipo")] string? Tipo = null,
    [property: JsonPropertyName("epaId")] int? EpaId = null,
    [property: JsonPropertyName("cultivoId")] int? CultivoId = null,
    [property: JsonPropertyName("loteId")] int? LoteId = null,
    [property: JsonPropertyName("subLoteId")] int? SubLoteId = null,
    [property: JsonPropertyName("zona")] string? Zona = null,
    [property: JsonPropertyName("fecha")] string? Fecha = null,
    [property: JsonPropertyName("gravedad")] string? Gravedad = null,
    [property: JsonPropertyName("estado")] string? Estado = null,
    [property: JsonPropertyName("descripcion")] string? Descripcion = null,
    [property: JsonPropertyName("evidencias")] List<string>? Evidencias = null);

/// <summary>Tratamiento tal como lo devuelven GET, POST y PATCH /tratamientos-fitosanitarios.</summary>
public sealed record TratamientoApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("cultivo")] string? Cultivo,
    [property: JsonPropertyName("lote")] string? Lote,
    [property: JsonPropertyName("sublote")] string? Sublote,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("fechaAplicacion")] string? FechaAplicacion,
    [property: JsonPropertyName("responsable")] string? Responsable,
    [property: JsonPropertyName("producto")] string? Producto,
    [property: JsonPropertyName("dosis")] string? Dosis,
    [property: JsonPropertyName("metodoAplicacion")] string? MetodoAplicacion,
    [property: JsonPropertyName("contingenciaId"), JsonConverter(typeof(StringOrNumberConverter))] string? ContingenciaId,
    [property: JsonPropertyName("contingencia")] string? Contingencia,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("aprobacion")] string? Aprobacion,
    [property: JsonPropertyName("aprobadoPor")] string? AprobadoPor,
    [property: JsonPropertyName("registradoPorId"), JsonConverter(typeof(StringOrNumberConverter))] string? RegistradoPorId,
    [property: JsonPropertyName("autoAprobado")] bool? AutoAprobado,
    [property: JsonPropertyName("observaciones")] string? Observaciones,
    [property: JsonPropertyName("costo")] decimal? Costo);

/// <summary>Cuerpo de POST y PATCH /tratamientos-fitosanitarios.</summary>
public sealed record GuardarTratamientoRequestDto(
    [property: JsonPropertyName("nombre")] string? Nombre = null,
    [property: JsonPropertyName("tipo")] string? Tipo = null,
    [property: JsonPropertyName("cultivoId")] int? CultivoId = null,
    [property: JsonPropertyName("fechaAplicacion")] string? FechaAplicacion = null,
    [property: JsonPropertyName("responsable")] string? Responsable = null,
    [property: JsonPropertyName("producto")] string? Producto = null,
    [property: JsonPropertyName("dosis")] string? Dosis = null,
    [property: JsonPropertyName("metodoAplicacion")] string? MetodoAplicacion = null,
    [property: JsonPropertyName("contingenciaId")] int? ContingenciaId = null,
    [property: JsonPropertyName("estado")] string? Estado = null,
    [property: JsonPropertyName("costo")] decimal? Costo = null);

/// <summary>Cuerpo de POST /tratamientos-fitosanitarios/:id/aprobacion (solo administrador).</summary>
public sealed record DecidirAprobacionRequestDto(
    [property: JsonPropertyName("decision")] string Decision,
    [property: JsonPropertyName("observaciones")] string? Observaciones);

/// <summary>EPA (enfermedad, plaga o arvense) de GET /epas.</summary>
public sealed record EpaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre);
