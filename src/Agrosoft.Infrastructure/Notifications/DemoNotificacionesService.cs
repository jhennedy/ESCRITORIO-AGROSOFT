using Agrosoft.Core.Notifications;
using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Notifications;

/// <summary>
/// Datos de DEMOSTRACIÓN: las 7 notificaciones de MOCK_NOTIFICACIONES (mock.ts), 3 sin leer.
/// Se reemplazará por la API cuando exista el módulo de notificaciones.
/// </summary>
public sealed class DemoNotificacionesService : INotificacionesService
{
    private readonly Lock _candado = new();
    private readonly List<Notificacion> _notificaciones =
    [
        new("1", TipoNotificacion.Sensor, "pH fuera de rango",
            "El sensor pH 01 en Cultivo de Lechuga Sur registra 7.8, por encima del máximo recomendado (6.8).", "2026-08-10 08:12", false, UrgenciaNotificacion.Critica),
        new("2", TipoNotificacion.Incidencia, "Incidencia activa sin resolver",
            "La incidencia \"Infestación de áfidos\" en Cultivo de Tomate Norte lleva 5 días sin actualizarse.", "2026-08-10 07:45", false, UrgenciaNotificacion.Alta),
        new("3", TipoNotificacion.Tratamiento, "Tratamiento próximo a vencer",
            "El tratamiento con Cobre Oxicloruro en Invernadero Principal vence el 12 de agosto.", "2026-08-10 07:00", false, UrgenciaNotificacion.Alta),
        new("4", TipoNotificacion.Inventario, "Stock bajo: Fertilizante NPK",
            "El fertilizante NPK 20-20-20 está por debajo del stock mínimo (25 kg de 30 kg mínimo).", "2026-08-09 18:30", true, UrgenciaNotificacion.Alta),
        new("5", TipoNotificacion.Sensor, "Sensor desconectado",
            "El Sensor de Lluvia 01 en Parcela Experimental lleva 3 horas sin enviar datos.", "2026-08-10 05:00", true, UrgenciaNotificacion.Normal),
        new("6", TipoNotificacion.Tarea, "Tarea vencida",
            "El \"Informe mensual de producción\" asignado a Carlos Mendoza venció el 5 de agosto.", "2026-08-05 23:59", true, UrgenciaNotificacion.Normal),
        new("7", TipoNotificacion.Inventario, "Producto agotado: Cobre Oxicloruro",
            "El Cobre Oxicloruro 50% está completamente agotado en la bodega de agroquímicos.", "2026-08-08 10:15", true, UrgenciaNotificacion.Alta),
    ];

    public Task<int> ContarNoLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult(_notificaciones.Count(n => !n.Leida));
        }
    }

    public Task<IReadOnlyList<Notificacion>> ObtenerAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Notificacion>>(_notificaciones.ToList());
        }
    }

    public Task MarcarLeidaAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var indice = _notificaciones.FindIndex(n => n.Id == id);
            if (indice >= 0)
            {
                _notificaciones[indice] = _notificaciones[indice] with { Leida = true };
            }
        }

        return Task.CompletedTask;
    }

    public Task MarcarTodasLeidasAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            for (var i = 0; i < _notificaciones.Count; i++)
            {
                _notificaciones[i] = _notificaciones[i] with { Leida = true };
            }
        }

        return Task.CompletedTask;
    }
}
