namespace Agrosoft.Core.Reports;

/// <summary>Tipos de reporte (ReportType de Reportes.tsx).</summary>
public enum TipoReporte
{
    Ventas,
    Produccion,
    Inventario,
}

/// <summary>Tono del estado de una fila del reporte de inventario.</summary>
public enum TonoReporte
{
    Ninguno,
    Normal,
    Advertencia,
    Peligro,
}

public sealed record IndicadorReporte(string Rotulo, string Valor);

/// <summary>Barra horizontal de la gráfica; <see cref="Minimo"/> marca el stock mínimo (0–100) cuando aplica.</summary>
public sealed record BarraReporte(string Rotulo, string Valor, double Porcentaje, double? Minimo = null);

/// <summary>Fila de la tabla; la última celda puede llevar un tono de estado.</summary>
public sealed record FilaReporte(IReadOnlyList<string> Celdas, bool EsTotal = false, TonoReporte Tono = TonoReporte.Ninguno);

/// <summary>Contenido de un reporte (ReportDefinition).</summary>
public sealed record DefinicionReporte(
    string Titulo,
    IReadOnlyList<IndicadorReporte> Indicadores,
    string TituloGrafica,
    string SubtituloGrafica,
    IReadOnlyList<BarraReporte> Barras,
    IReadOnlyList<string> Columnas,
    IReadOnlyList<FilaReporte> Filas,
    string Nota);

/// <summary>Reportes y trazabilidad.</summary>
public interface IReportesService
{
    /// <summary>Nombres de las unidades productivas para el filtro.</summary>
    Task<IReadOnlyList<string>> ObtenerUnidadesProductivasAsync(CancellationToken cancellationToken = default);

    /// <summary>Reporte del tipo, periodo y unidad; null si no hay datos en ese periodo.</summary>
    Task<DefinicionReporte?> GenerarAsync(TipoReporte tipo, DateOnly inicio, DateOnly fin, string unidad, CancellationToken cancellationToken = default);
}
