using System.Text.Json;
using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de identidad/notificaciones (vista de MisNotificacionesUseCase). Ver docs/api/notificaciones.md.

/// <summary>Notificación de GET /notificaciones.</summary>
public sealed record NotificacionApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("titulo")] string? Titulo,
    [property: JsonPropertyName("mensaje")] string? Mensaje,
    [property: JsonPropertyName("leida")] bool? Leida,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("metadata")] JsonElement? Metadata,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha);

/// <summary>Respuesta de GET /notificaciones/conteo.</summary>
public sealed record ConteoNotificacionesDto([property: JsonPropertyName("noLeidas")] int NoLeidas);
