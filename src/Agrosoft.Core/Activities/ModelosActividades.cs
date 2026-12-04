namespace Agrosoft.Core.Activities;

/// <summary>Estado de una actividad de campo (ESTADO de Actividades.tsx).</summary>
public enum EstadoActividad
{
    Completada,
    EnProgreso,
    Pendiente,
}

/// <summary>
/// Labor de campo (Actividad de mock.ts) con los datos de ACTIVITY_META: ubicación, cultivo, tipo, subtipo y costo total.
/// </summary>
public sealed record Actividad(
    string Id,
    string Nombre,
    string UnidadId,
    string Unidad,
    string Lote,
    string Cultivo,
    string Tipo,
    string Subtipo,
    DateOnly Fecha,
    TimeOnly Hora,
    string Responsable,
    string Descripcion,
    IReadOnlyList<string> Insumos,
    IReadOnlyList<string> Herramientas,
    int Evidencias,
    EstadoActividad Estado,
    decimal Costo,
    string? LoteId = null,
    string? SubloteId = null,
    string? CultivoId = null,
    string? Prioridad = null);

/// <summary>Persona asignada a la actividad con sus horas y su tarifa.</summary>
public sealed record ResponsableActividad(string Nombre, double Horas, decimal Tarifa, string Rol)
{
    public decimal Costo => (decimal)Horas * Tarifa;
}

/// <summary>Costos desglosados de la actividad.</summary>
public sealed record CostosActividad(decimal ManoObra, decimal Insumos, decimal Servicios, decimal Depreciacion);

/// <summary>Insumo reservado para la actividad y su uso real.</summary>
public sealed record InsumoActividad(string Nombre, double Reservado, double Usado, string Unidad, decimal CostoUnitario, string Almacen, double DisponibleDespues)
{
    public decimal CostoTotal => (decimal)Usado * CostoUnitario;
}

/// <summary>Herramienta o maquinaria ocupada por la actividad.</summary>
public sealed record HerramientaActividad(string Nombre, string Tipo, double Horas, decimal DepreciacionHora, int Unidades, string Almacen);

/// <summary>Servicio o maquinaria contratada.</summary>
public sealed record ServicioActividad(string Nombre, string Proveedor, double Horas, decimal PrecioHora)
{
    public decimal Costo => (decimal)Horas * PrecioHora;
}

/// <summary>Datos del detalle de la actividad (ACTIVITY_DETAIL_META de Actividades.tsx).</summary>
public sealed record DetalleActividad(
    double Horas,
    int Plantas,
    decimal TarifaHora,
    string MotivoCambio,
    IReadOnlyList<ResponsableActividad> Responsables,
    CostosActividad Costos,
    IReadOnlyList<InsumoActividad> Insumos,
    IReadOnlyList<HerramientaActividad> Herramientas,
    IReadOnlyList<ServicioActividad> Servicios,
    string EvidenciaAntes,
    string EvidenciaDespues,
    IReadOnlyList<string> EvidenciasCargadas,
    IReadOnlyList<CambioActividad>? Historial = null)
{
    /// <summary>FALLBACK_DETAIL_META con el responsable de la actividad.</summary>
    public static DetalleActividad Vacio(string responsable) => new(
        0, 0, 0, "Actividad actualizada",
        [new ResponsableActividad(responsable, 0, 0, "Responsable principal")],
        new CostosActividad(0, 0, 0, 0), [], [],
        [new ServicioActividad("Sin servicio asociado", "—", 0, 0)],
        "Antes de la actividad", "Después de la actividad", []);
}

/// <summary>Insumo que se puede reservar al programar una actividad (RESERVABLE_SUPPLIES).</summary>
public sealed record InsumoReservable(string ItemId, string Nombre, string Unidad, string Almacen, double StockTotal, double Disponible, decimal CostoUnitario);

/// <summary>Herramienta o maquinaria que se puede ocupar (RESERVABLE_TOOLS).</summary>
public sealed record HerramientaReservable(string ItemId, string Nombre, int Total, int Disponible, string Tipo, string Almacen);

/// <summary>Labores de campo: registro, detalle, estados y reservas de inventario.</summary>
public interface IActividadesService
{
    Task<IReadOnlyList<Actividad>> ObtenerActividadesAsync(CancellationToken cancellationToken = default);

    Task<Actividad?> ObtenerActividadAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Detalle de la actividad, o el detalle vacío si no tiene datos registrados.</summary>
    Task<DetalleActividad> ObtenerDetalleAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Programa una actividad nueva con su detalle (responsables, insumos y herramientas reservadas).</summary>
    Task<Actividad> RegistrarAsync(Actividad actividad, DetalleActividad detalle, CancellationToken cancellationToken = default);

    /// <summary>Actualiza los datos generales de una actividad existente.</summary>
    Task GuardarActividadAsync(Actividad actividad, CancellationToken cancellationToken = default);

    Task GuardarDetalleAsync(string id, DetalleActividad detalle, CancellationToken cancellationToken = default);

    /// <summary>Cambia el estado y guarda el motivo. Al completarla, las reservas de la actividad se liberan.</summary>
    Task CambiarEstadoAsync(string id, EstadoActividad estado, string motivo, CancellationToken cancellationToken = default);

    /// <summary>Insumos reservables con el disponible descontando lo reservado por actividades sin completar.</summary>

    Task<IReadOnlyList<InsumoReservable>> ObtenerInsumosReservablesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HerramientaReservable>> ObtenerHerramientasReservablesAsync(CancellationToken cancellationToken = default);

    /// <summary>Lotes, sublotes, cultivos y personal que se pueden elegir al registrar una actividad.</summary>
    Task<OpcionesActividad> ObtenerOpcionesAsync(CancellationToken cancellationToken = default);

    /// <summary>Adjunta una fotografía como evidencia. Con datos simulados solo se guarda su nombre en el detalle.</summary>
    Task AgregarEvidenciaAsync(string id, string rutaImagen, CancellationToken cancellationToken = default);
}

/// <summary>
/// Entrada real del historial de la actividad (quién cambió qué y por qué). Con datos simulados el detalle no la trae
/// (<see cref="DetalleActividad.Historial"/> es null) y la pantalla muestra el historial de ejemplo del prototipo.
/// </summary>
public sealed record CambioActividad(string Titulo, string Descripcion, string Motivo, string Usuario, DateTime Fecha);

/// <summary>Opciones de los selectores del formulario «Registrar actividad».</summary>
public sealed record OpcionesActividad(
    IReadOnlyList<string> Lotes,
    IReadOnlyList<string> Sublotes,
    IReadOnlyList<string> Cultivos,
    IReadOnlyList<string> Personal)
{
    /// <summary>Listas fijas del prototipo (modo simulado).</summary>
    public static OpcionesActividad Prototipo { get; } = new(
        ["Lote 1", "Lote 2", "Lote 3"],
        ["Sin sublote", "Sublote 1A", "Sublote 1B", "Sublote 3A"],
        ["Fríjol", "Tomate", "Lechuga", "Pepino"],
        ["Laura Gómez", "Andrés Ruiz", "Diego Hernández", "Patricia Ruiz"]);
}
