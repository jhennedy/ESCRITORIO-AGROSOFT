using Agrosoft.Core.Common;

namespace Agrosoft.Core.Territory;

/// <summary>
/// Datos del módulo Territorio: unidades productivas, lotes, sublotes y cultivos.
/// </summary>
/// <remarks>
/// Las eliminaciones devuelven un error descriptivo cuando el registro tiene dependencias, con los mismos
/// mensajes del prototipo ("El lote no se puede eliminar porque tiene 2 sublotes...").
/// </remarks>
public interface ITerritorioService
{
    Task<IReadOnlyList<UnidadProductiva>> ObtenerUnidadesAsync(CancellationToken cancellationToken = default);

    Task<UnidadProductiva?> ObtenerUnidadAsync(string unidadId, CancellationToken cancellationToken = default);

    Task<UnidadProductiva> GuardarUnidadAsync(UnidadProductiva unidad, CancellationToken cancellationToken = default);

    Task<Result<bool>> EliminarUnidadAsync(string unidadId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Lote>> ObtenerLotesAsync(string unidadId, CancellationToken cancellationToken = default);

    Task<Lote> GuardarLoteAsync(Lote lote, CancellationToken cancellationToken = default);

    Task<Result<bool>> EliminarLoteAsync(string loteId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Sublote>> ObtenerSublotesAsync(string unidadId, CancellationToken cancellationToken = default);

    Task<Sublote> GuardarSubloteAsync(Sublote sublote, CancellationToken cancellationToken = default);

    Task<Result<bool>> EliminarSubloteAsync(string subloteId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Cultivo>> ObtenerCultivosAsync(string unidadId, CancellationToken cancellationToken = default);

    Task<Cultivo> GuardarCultivoAsync(Cultivo cultivo, CancellationToken cancellationToken = default);

    Task<Result<bool>> EliminarCultivoAsync(string cultivoId, CancellationToken cancellationToken = default);

    /// <summary>Resuelve los nombres de la ubicación de un cultivo, o null si ya no existe.</summary>
    Task<ContextoCultivo?> ObtenerContextoCultivoAsync(string cultivoId, CancellationToken cancellationToken = default);

    /// <summary>Usuarios activos que pueden ser responsables o encargados.</summary>
    Task<IReadOnlyList<PersonaResponsable>> ObtenerResponsablesAsync(CancellationToken cancellationToken = default);
}
