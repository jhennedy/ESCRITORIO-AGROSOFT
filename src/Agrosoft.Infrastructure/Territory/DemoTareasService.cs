using Agrosoft.Core.Territory;

namespace Agrosoft.Infrastructure.Territory;

/// <summary>
/// Tareas del calendario SIMULADAS en memoria con MOCK_TAREAS del prototipo.
/// Se reemplazará por la API cuando el backend exponga las tareas.
/// </summary>
public sealed class DemoTareasService : ITareasService
{
    private readonly Lock _candado = new();
    private readonly List<Tarea> _tareas =
    [
        new("1", "Aplicar tratamiento fungicida", "Segunda aplicación de cobre oxicloruro en invernadero.", "Invernadero Principal", "Andrés Torres", new DateOnly(2026, 8, 10), new TimeOnly(7, 0), PrioridadTareaCalendario.Alta, EstadoTarea.Pendiente),
        new("2", "Monitoreo semanal de plagas", "Revisión de trampas y conteo de insectos en todas las unidades.", "Todas", "Diego Hernández", new DateOnly(2026, 8, 10), new TimeOnly(8, 0), PrioridadTareaCalendario.Media, EstadoTarea.EnProgreso),
        new("3", "Calibración de sensores", "Calibración mensual de todos los sensores de pH y conductividad.", "Cultivo de Lechuga Sur", "Laura Gómez", new DateOnly(2026, 8, 12), new TimeOnly(9, 0), PrioridadTareaCalendario.Media, EstadoTarea.Pendiente),
        new("4", "Cosecha de tomate cherry", "Primera cosecha de la temporada. Lote 3A y 3B.", "Cultivo de Tomate Norte", "Andrés Torres", new DateOnly(2026, 8, 15), new TimeOnly(6, 0), PrioridadTareaCalendario.Alta, EstadoTarea.Pendiente),
        new("5", "Informe mensual de producción", "Elaborar informe de producción y ventas para julio 2026.", "Todas", "Carlos Mendoza", new DateOnly(2026, 8, 5), new TimeOnly(10, 0), PrioridadTareaCalendario.Baja, EstadoTarea.Vencida),
        new("6", "Renovar sustrato vivero", "Cambio de sustrato en bandejas de germinación zona A.", "Vivero Agrosoft", "Patricia Ruiz", new DateOnly(2026, 8, 8), new TimeOnly(7, 0), PrioridadTareaCalendario.Baja, EstadoTarea.Completada),
    ];

    public IReadOnlyList<string> Unidades { get; } =
        ["Todas", "Cultivo de Tomate Norte", "Invernadero Principal", "Parcela Experimental", "Vivero Agrosoft", "Cultivo de Lechuga Sur"];

    public IReadOnlyList<string> Responsables { get; } =
        ["Andrés Torres", "Diego Hernández", "Laura Gómez", "Patricia Ruiz", "Carlos Mendoza"];

    public Task<IReadOnlyList<Tarea>> ObtenerTareasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Tarea>>(_tareas.ToList());
        }
    }

    public Task<Tarea> GuardarTareaAsync(Tarea tarea, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tarea);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(tarea.Id))
            {
                // Igual que el prototipo, las tareas nuevas aparecen primero.
                var nueva = tarea with { Id = $"t-{Guid.NewGuid():N}"[..14] };
                _tareas.Insert(0, nueva);
                return Task.FromResult(nueva);
            }

            var indice = _tareas.FindIndex(t => t.Id == tarea.Id);
            if (indice >= 0)
            {
                _tareas[indice] = tarea;
            }
            else
            {
                _tareas.Insert(0, tarea);
            }

            return Task.FromResult(tarea);
        }
    }

    public Task EliminarTareaAsync(string tareaId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _tareas.RemoveAll(t => t.Id == tareaId);
            return Task.CompletedTask;
        }
    }
}
