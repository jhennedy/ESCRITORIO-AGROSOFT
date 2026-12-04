using Agrosoft.Core.Users;

namespace Agrosoft.Core.Phytosanitary;

public enum GravedadContingencia
{
    Baja,
    Media,
    Alta,
    Critica,
}

public enum EstadoContingencia
{
    Activa,
    EnSeguimiento,
    Resuelta,
    Cerrada,
}

/// <summary>
/// Contingencia: plaga, enfermedad o incidente del cultivo (Incidencia de mock.ts). <see cref="Fotos"/> son las rutas
/// locales de las fotografías elegidas al registrarla (se envían al guardar; <see cref="Evidencias"/> es su número).
/// </summary>
public sealed record Contingencia(
    string Id,
    string Nombre,
    string UnidadId,
    string Unidad,
    string Tipo,
    string Zona,
    DateOnly Fecha,
    string Descripcion,
    GravedadContingencia Gravedad,
    EstadoContingencia Estado,
    string Responsable,
    int Evidencias,
    string? LoteId = null,
    string? SubloteId = null,
    string? CultivoId = null,
    IReadOnlyList<string>? Fotos = null);

/// <summary>
/// Listas de los formularios de contingencias y tratamientos: EPA, responsables y origen del tratamiento (contingencias
/// del cultivo y "Aplicación preventiva"). En modo simulado son las del prototipo; en modo API, las del servidor.
/// </summary>
public sealed record OpcionesFitosanitario(
    IReadOnlyList<string> Epas,
    IReadOnlyList<string> Responsables,
    IReadOnlyList<string> Origenes)
{
    /// <summary>Origen de un tratamiento que no atiende ninguna contingencia.</summary>
    public const string OrigenPreventivo = "Aplicación preventiva";

    public static OpcionesFitosanitario Prototipo { get; } = new(
        ["Áfidos", "Mildiu", "Mosca blanca", "Trips", "Deficiencia nutricional"],
        ["Laura Gómez", "Andrés Ruiz", "Diego Hernández"],
        ["Infestación de áfidos", "Mildiu polvoroso", "Deficiencia de nitrógeno", OrigenPreventivo]);
}

public enum EstadoTratamiento
{
    Programado,
    EnEjecucion,
    Seguimiento,
    Finalizado,
}

public enum AprobacionTratamiento
{
    Pendiente,
    Aprobado,
    Rechazado,
}

/// <summary>Tratamiento fitosanitario con su flujo de aprobación (TreatmentRecord de Tratamientos.tsx).</summary>
public sealed record Tratamiento(
    string Id,
    string Nombre,
    string Tipo,
    string Cultivo,
    string Unidad,
    string Lote,
    string Sublote,
    DateOnly FechaAplicacion,
    string Responsable,
    string Producto,
    string Dosis,
    string Metodo,
    string Origen,
    EstadoTratamiento Estado,
    AprobacionTratamiento Aprobacion,
    decimal Costo,
    string Observaciones,
    Rol CreadoPorRol,
    string? CreadoPorId = null,
    string? DecididoPor = null,
    string? CultivoId = null);

/// <summary>Control fitosanitario: contingencias, tratamientos y aprobaciones.</summary>
public interface IFitosanitarioService
{
    Task<IReadOnlyList<Contingencia>> ObtenerContingenciasAsync(CancellationToken cancellationToken = default);

    Task<Contingencia> GuardarContingenciaAsync(Contingencia contingencia, CancellationToken cancellationToken = default);

    Task EliminarContingenciaAsync(string id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Tratamiento>> ObtenerTratamientosAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Guarda un tratamiento nuevo o existente. Si el existente estaba por aprobar y llega aprobado o rechazado, registra
    /// esa decisión (con <see cref="Tratamiento.Observaciones"/>).
    /// </summary>
    Task<Tratamiento> GuardarTratamientoAsync(Tratamiento tratamiento, CancellationToken cancellationToken = default);

    /// <summary>Listas de los formularios. <paramref name="cultivoId"/> limita los orígenes a las contingencias de ese cultivo.</summary>
    Task<OpcionesFitosanitario> ObtenerOpcionesAsync(string? cultivoId, CancellationToken cancellationToken = default);
}
