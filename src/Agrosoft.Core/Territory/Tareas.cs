namespace Agrosoft.Core.Territory;

/// <summary>Prioridad de una tarea del calendario.</summary>
public enum PrioridadTareaCalendario
{
    Baja,
    Media,
    Alta,
}

/// <summary>Estado de una tarea del calendario.</summary>
public enum EstadoTarea
{
    Pendiente,
    EnProgreso,
    Completada,
    Vencida,
}

/// <summary>Tarea programada (Tarea de mock.ts, usada en Calendario.tsx).</summary>
public sealed record Tarea(
    string Id,
    string Titulo,
    string Descripcion,
    string Unidad,
    string Responsable,
    DateOnly Fecha,
    TimeOnly Hora,
    PrioridadTareaCalendario Prioridad,
    EstadoTarea Estado);

/// <summary>Tareas del calendario (módulo Territorio).</summary>
public interface ITareasService
{
    Task<IReadOnlyList<Tarea>> ObtenerTareasAsync(CancellationToken cancellationToken = default);

    Task<Tarea> GuardarTareaAsync(Tarea tarea, CancellationToken cancellationToken = default);

    Task EliminarTareaAsync(string tareaId, CancellationToken cancellationToken = default);

    /// <summary>Unidades que se pueden asignar a una tarea (UNIDADES_OPT del prototipo).</summary>
    IReadOnlyList<string> Unidades { get; }

    /// <summary>Responsables que se pueden asignar a una tarea (RESPONSABLES del prototipo).</summary>
    IReadOnlyList<string> Responsables { get; }
}
