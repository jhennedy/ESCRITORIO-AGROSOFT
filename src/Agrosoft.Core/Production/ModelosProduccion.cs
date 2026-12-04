namespace Agrosoft.Core.Production;

public enum CalidadCosecha
{
    Excelente,
    Buena,
    Regular,
    Baja,
}

/// <summary>Cosecha registrada (Cosecha de mock.ts). Su Id es el lote de producción que se vende en Ventas.</summary>
public sealed record Cosecha(
    string Id,
    string UnidadId,
    string Unidad,
    string Cultivo,
    double Cantidad,
    string UnidadMedida,
    DateOnly Fecha,
    string Responsable,
    CalidadCosecha Calidad,
    string Observaciones,
    string? LoteId = null,
    string? SubloteId = null,
    string? CultivoId = null);

/// <summary>Producción y registro de cosechas.</summary>
public interface ICosechasService
{
    Task<IReadOnlyList<Cosecha>> ObtenerCosechasAsync(CancellationToken cancellationToken = default);

    Task<Cosecha> GuardarCosechaAsync(Cosecha cosecha, CancellationToken cancellationToken = default);

    Task EliminarCosechaAsync(string id, CancellationToken cancellationToken = default);
}
