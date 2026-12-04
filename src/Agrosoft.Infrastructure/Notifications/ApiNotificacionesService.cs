using System.Globalization;
using System.Text.Json;
using Agrosoft.Core.Notifications;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Notifications;

/// <summary>
/// Notificaciones del usuario autenticado contra la API NestJS (el token dice de quién son).
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/notificaciones.md. Las crea el backend al registrar contingencias, tratamientos,
/// actividades asignadas, stock bajo, alertas de sensores, etc.</para>
/// <para>El backend no guarda la urgencia: se deduce del tipo y de la gravedad de sus datos (pendiente NO1).</para>
/// </remarks>
public sealed class ApiNotificacionesService(IApiClient api) : INotificacionesService
{
    public async Task<int> ContarNoLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        (await api.GetAsync<ConteoNotificacionesDto>(ApiEndpoints.ConteoNotificaciones, cancellationToken)).NoLeidas;

    public async Task<IReadOnlyList<Notificacion>> ObtenerAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        var filas = await api.GetAsync<List<NotificacionApiDto>>($"{ApiEndpoints.Notificaciones}?limite=200", cancellationToken);
        return filas.Where(n => !string.IsNullOrEmpty(n.Id)).Select(Mapear).ToList();
    }

    public Task MarcarLeidaAsync(string id, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Patch, ApiEndpoints.NotificacionLeida(id), cancellationToken: cancellationToken);

    public Task MarcarTodasLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Patch, ApiEndpoints.LeerTodasNotificaciones, cancellationToken: cancellationToken);

    // ── Mapeos (internos para las pruebas) ──

    internal static Notificacion Mapear(NotificacionApiDto dto) => new(
        dto.Id ?? string.Empty,
        LeerTipo(dto.Tipo),
        dto.Titulo ?? string.Empty,
        dto.Mensaje ?? string.Empty,
        (dto.Fecha ?? DateTimeOffset.Now).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        dto.Leida ?? false,
        LeerUrgencia(dto.Tipo, dto.Metadata));

    internal static TipoNotificacion LeerTipo(string? tipo) => tipo switch
    {
        "contingencia_fitosanitaria" => TipoNotificacion.Incidencia,
        { } t when t.StartsWith("tratamiento", StringComparison.Ordinal) => TipoNotificacion.Tratamiento,
        "stock_bajo" or "reserva_vencida" => TipoNotificacion.Inventario,
        "alerta_sensor" => TipoNotificacion.Sensor,
        _ => TipoNotificacion.Tarea,
    };

    /// <summary>NO1: gravedad de los datos ("critica"/"alta") o, si no hay, la del tipo.</summary>
    internal static UrgenciaNotificacion LeerUrgencia(string? tipo, JsonElement? metadata)
    {
        if (metadata is { ValueKind: JsonValueKind.Object } datos
            && datos.TryGetProperty("gravedad", out var gravedad) && gravedad.ValueKind == JsonValueKind.String)
        {
            return gravedad.GetString() switch
            {
                "critica" => UrgenciaNotificacion.Critica,
                "alta" => UrgenciaNotificacion.Alta,
                _ => UrgenciaNotificacion.Normal,
            };
        }

        return tipo switch
        {
            "alerta_sensor" => UrgenciaNotificacion.Critica,
            "tratamiento_pendiente" or "stock_bajo" or "reserva_vencida" or "contingencia_fitosanitaria" => UrgenciaNotificacion.Alta,
            _ => UrgenciaNotificacion.Normal,
        };
    }
}
