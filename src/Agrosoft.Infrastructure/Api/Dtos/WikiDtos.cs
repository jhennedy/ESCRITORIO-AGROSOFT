using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de la Wiki: fichas EPA de produccion/epa (EpaService.vista, CrearEpaDto/ActualizarEpaDto). Ver docs/api/wiki.md.

/// <summary>Ficha de GET /epas (sin fotos) y de POST/PATCH /epas (con fotos).</summary>
public sealed record FichaEpaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("tipoEpa")] string? TipoEpa,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("sintomas")] string? Sintomas,
    [property: JsonPropertyName("manejoYControl")] string? ManejoYControl,
    [property: JsonPropertyName("tiposCultivo")] List<TipoCultivoWikiDto>? TiposCultivo,
    [property: JsonPropertyName("creadoPor")] string? CreadoPor,
    [property: JsonPropertyName("createdAt")] DateTimeOffset? CreatedAt);

public sealed record TipoCultivoWikiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre);

/// <summary>Cuerpo de POST /epas y PATCH /epas/:id (el autor sale del token).</summary>
public sealed record GuardarFichaEpaRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("tipoEpa")] string TipoEpa,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("manejoYControl")] string ManejoYControl);

/// <summary>Respuesta de GET /agrovision/catalogo (catálogo público de AgroVisión).</summary>
public sealed record CatalogoAgroVisionDto(
    [property: JsonPropertyName("total")] int? Total,
    [property: JsonPropertyName("fichas")] List<FichaAgroVisionDto>? Fichas);

/// <summary>Ficha de AgroVisión (https://agrovision.sbs/docs).</summary>
public sealed record FichaAgroVisionDto(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("clave")] string? Clave,
    [property: JsonPropertyName("nombreComun")] string? NombreComun,
    [property: JsonPropertyName("nombreCientifico")] string? NombreCientifico,
    [property: JsonPropertyName("sinonimos")] List<string>? Sinonimos,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("cultivo")] string? Cultivo,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("sintomas")] string? Sintomas,
    [property: JsonPropertyName("organosAfectados")] List<string>? OrganosAfectados,
    [property: JsonPropertyName("hospederos")] List<string>? Hospederos,
    [property: JsonPropertyName("fotoUrl")] string? FotoUrl,
    [property: JsonPropertyName("avalada")] bool? Avalada,
    [property: JsonPropertyName("medidasContencion")] System.Text.Json.JsonElement? MedidasContencion,
    [property: JsonPropertyName("protocoloQuimico")] System.Text.Json.JsonElement? ProtocoloQuimico);
