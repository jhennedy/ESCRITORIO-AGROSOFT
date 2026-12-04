namespace Agrosoft.Core.Territory;

/// <summary>Estado de una unidad productiva (ESTADO_CONFIG de UnidadesProductivas.tsx).</summary>
public enum EstadoUnidad
{
    Activa,
    EnSeguimiento,
    EnRiesgo,
    Inactiva,
}

/// <summary>Estado de un lote o sublote.</summary>
public enum EstadoArea
{
    Activo,
    Inactivo,
}

/// <summary>Estado de un cultivo (ESTADOS_CULTIVO de DetalleUnidad.tsx).</summary>
public enum EstadoCultivo
{
    Activo,
    EnDesarrollo,
    Finalizado,
    Cancelado,
}

/// <summary>Punto de un polígono en coordenadas WGS 84 (grados decimales).</summary>
public sealed record PuntoGeografico(double Latitud, double Longitud);

/// <summary>Unidad productiva: agrupa lotes, sublotes y cultivos.</summary>
public sealed record UnidadProductiva(
    string Id,
    string Nombre,
    string Descripcion,
    string? ResponsableId,
    string Responsable,
    EstadoUnidad Estado,
    DateOnly FechaRegistro,
    int LotesRegistrados,
    int SublotesRegistrados,
    int CultivosActivos,
    double AreaHa);

/// <summary>Lote de una unidad, con su polígono GeoJSON (anillo sin repetir el primer punto).</summary>
public sealed record Lote(
    string Id,
    string UnidadId,
    string Nombre,
    EstadoArea Estado,
    string Descripcion,
    IReadOnlyList<PuntoGeografico> Poligono,
    double AreaM2,
    PuntoGeografico Centroide)
{
    public double AreaHa => AreaM2 / 10000;
}

/// <summary>Sublote dentro de un lote.</summary>
public sealed record Sublote(
    string Id,
    string LoteId,
    string Nombre,
    EstadoArea Estado,
    string Descripcion,
    IReadOnlyList<PuntoGeografico> Poligono,
    double AreaM2,
    PuntoGeografico Centroide)
{
    public double AreaHa => AreaM2 / 10000;
}

/// <summary>Cultivo sembrado en un lote (y opcionalmente en un sublote). Imagen: ruta local de la foto, si se adjuntó.</summary>
public sealed record Cultivo(
    string Id,
    string UnidadId,
    string LoteId,
    string? SubloteId,
    string Nombre,
    string Tipo,
    DateOnly FechaSiembra,
    DateOnly? FechaFinalizacion,
    EstadoCultivo Estado,
    string? EncargadoId,
    string Descripcion,
    decimal CostoTotal,
    string? Imagen = null);

/// <summary>Usuario que puede ser responsable de una unidad o encargado de un cultivo.</summary>
public sealed record PersonaResponsable(string Id, string NombreCompleto);

/// <summary>Cultivo activo con los nombres de su ubicación ya resueltos (CropContext del prototipo).</summary>
public sealed record ContextoCultivo(
    string CultivoId,
    string CultivoNombre,
    string UnidadId,
    string UnidadNombre,
    string LoteId,
    string LoteNombre,
    string? SubloteId,
    string? SubloteNombre);

/// <summary>Tipos de cultivo disponibles (TIPOS_CULTIVO del prototipo, "valores por confirmar con el cliente").</summary>
public static class TiposCultivo
{
    public static IReadOnlyList<string> Todos { get; } =
        ["Hortalizas", "Frutales", "Granos", "Tubérculos", "Leguminosas", "Forrajes", "Ornamentales", "Otro"];
}

/// <summary>
/// Cultivo que se va a finalizar registrando su cosecha (agrosoft_pending_harvest del prototipo).
/// Lo envía "Finalizar" en la pestaña Cultivos y lo recibe el módulo Cosechas.
/// </summary>
public sealed record CosechaPendiente(
    string CultivoId,
    string CultivoNombre,
    string UnidadId,
    string UnidadNombre,
    string LoteId,
    string LoteNombre,
    string SubloteId,
    string SubloteNombre);
