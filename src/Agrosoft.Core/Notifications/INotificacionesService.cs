using Agrosoft.Core.Users;

namespace Agrosoft.Core.Notifications;

/// <summary>Origen de la notificación (tipo de Notificacion en mock.ts).</summary>
public enum TipoNotificacion
{
    Incidencia,
    Tratamiento,
    Inventario,
    Sensor,
    Tarea,
}

/// <summary>Urgencia de la notificación.</summary>
public enum UrgenciaNotificacion
{
    Normal,
    Alta,
    Critica,
}

/// <summary>Alerta del sistema para el usuario (Notificacion de mock.ts).</summary>
public sealed record Notificacion(
    string Id,
    TipoNotificacion Tipo,
    string Titulo,
    string Descripcion,
    string Fecha,
    bool Leida,
    UrgenciaNotificacion Urgencia);

/// <summary>Notificaciones del usuario (campana de la barra superior y página Notificaciones).</summary>
public interface INotificacionesService
{
    /// <summary>Cantidad de notificaciones sin leer que se muestra en la campana.</summary>
    Task<int> ContarNoLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Notificacion>> ObtenerAsync(Usuario usuario, CancellationToken cancellationToken = default);

    Task MarcarLeidaAsync(string id, CancellationToken cancellationToken = default);

    Task MarcarTodasLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default);
}
