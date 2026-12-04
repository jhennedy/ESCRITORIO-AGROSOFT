using Agrosoft.Core.Reports;

namespace Agrosoft.Infrastructure.Reports;

/// <summary>
/// Reportes SIMULADOS con los datos de REPORTS de Reportes.tsx. Solo hay datos entre el 01/10/2026 y el 08/11/2026.
/// Se reemplazará por la API cuando el backend genere los reportes.
/// </summary>
public sealed class DemoReportesService : IReportesService
{
    /// <summary>Retardo de "Actualizando…" (420 ms en el prototipo).</summary>
    public TimeSpan Retardo { get; init; } = TimeSpan.FromMilliseconds(420);

    private static readonly DateOnly InicioDatos = new(2026, 10, 1);
    private static readonly DateOnly FinDatos = new(2026, 11, 8);

    private static readonly Dictionary<TipoReporte, DefinicionReporte> Reportes = new()
    {
        [TipoReporte.Ventas] = new(
            "Rendimiento de ventas de cosechas",
            [
                new("Ingresos por ventas", "$ 637.000"), new("Costo de lo vendido", "$ 258.144"),
                new("Utilidad", "$ 378.856"), new("Margen", "59,5 %"), new("Kg vendidos", "228,5 kg"),
            ],
            "Ingresos por cultivo", "Ventas facturadas en el periodo, sin ventas anuladas.",
            [new("Tomate · Hortalizas", "$ 239.000", 100), new("Fríjol · Pancoger", "$ 182.000", 76), new("Maíz · Pancoger", "$ 216.000", 90)],
            ["Cultivo", "Unidad productiva", "Kg vendidos", "Precio promedio / kg", "Ingresos", "Costo", "Utilidad", "Margen"],
            [
                new(["Tomate", "Hortalizas", "80,5 kg", "$ 2.969", "$ 239.000", "$ 96.144", "$ 142.856", "59,8 %"]),
                new(["Fríjol", "Pancoger", "68 kg", "$ 2.676", "$ 182.000", "$ 82.000", "$ 100.000", "54,9 %"]),
                new(["Maíz", "Pancoger", "80 kg", "$ 2.700", "$ 216.000", "$ 80.000", "$ 136.000", "63,0 %"]),
                new(["Total", "Todas", "228,5 kg", "$ 2.788", "$ 637.000", "$ 258.144", "$ 378.856", "59,5 %"], EsTotal: true),
            ],
            "Utilidad = ingresos − costo de producción de los kg vendidos (costo unitario por kg del lote de producción)."),
        [TipoReporte.Produccion] = new(
            "Rendimiento de producción",
            [
                new("Total cosechado", "1.286,5 kg"), new("Lotes productivos", "4"),
                new("Kg/ha promedio", "6.127 kg/ha"), new("Kg/planta promedio", "4,8 kg"),
            ],
            "Kg cosechados por cultivo", "Producción cosechada y registrada en el periodo seleccionado.",
            [new("Tomate · Hortalizas", "520,5 kg", 100), new("Fríjol · Pancoger", "410 kg", 79), new("Maíz · Pancoger", "356 kg", 68)],
            ["Cultivo", "Lote", "Kg cosechados", "Área (ha)", "Kg/ha", "Kg/planta"],
            [
                new(["Tomate", "Lote 3", "520,5 kg", "0,08 ha", "6.506 kg/ha", "5,2 kg"]),
                new(["Fríjol", "Lote 1", "410 kg", "0,07 ha", "5.857 kg/ha", "4,6 kg"]),
                new(["Maíz", "Lote 2", "356 kg", "0,06 ha", "5.933 kg/ha", "4,5 kg"]),
                new(["Total", "3 lotes", "1.286,5 kg", "0,21 ha", "6.127 kg/ha", "4,8 kg"], EsTotal: true),
            ],
            "Los rendimientos se calculan con el área y la cantidad de plantas registradas para cada lote productivo."),
        [TipoReporte.Inventario] = new(
            "Inventario de insumos",
            [
                new("Total de insumos", "18"), new("Valor del inventario", "$ 4.856.000"),
                new("Entradas", "1.240 kg"), new("Salidas", "684,5 kg"), new("Insumos en alerta", "2"),
            ],
            "Stock actual vs stock mínimo", "Nivel disponible de cada insumo al cierre del periodo.",
            [
                new("Abono orgánico", "520 / 300 kg", 100, 58), new("Semilla de fríjol", "85 / 60 kg", 72, 51),
                new("Fungicida cúprico", "18 / 25 kg", 38, 53), new("Insecticida biológico", "0 / 12 L", 0, 25),
            ],
            ["Insumo", "Stock actual", "Entradas", "Salidas", "Valor", "Estado"],
            [
                new(["Abono orgánico", "520 kg", "800 kg", "280 kg", "$ 1.976.000", "Normal"], Tono: TonoReporte.Normal),
                new(["Semilla de fríjol", "85 kg", "160 kg", "75 kg", "$ 1.462.000", "Normal"], Tono: TonoReporte.Normal),
                new(["Fungicida cúprico", "18 kg", "80 kg", "62 kg", "$ 765.000", "Stock bajo"], Tono: TonoReporte.Advertencia),
                new(["Insecticida biológico", "0 L", "20 L", "20 L", "$ 0", "Agotado"], Tono: TonoReporte.Peligro),
                new(["Herbicida orgánico", "46 L", "90 L", "44 L", "$ 428.000", "Normal"], Tono: TonoReporte.Normal),
                new(["Guantes de nitrilo", "120 und", "190 und", "70 und", "$ 225.000", "Normal"], Tono: TonoReporte.Normal),
            ],
            "Las alertas comparan el stock disponible con el stock mínimo configurado para cada insumo."),
    };

    public Task<IReadOnlyList<string>> ObtenerUnidadesProductivasAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(["Hortalizas", "Pancoger", "Vivero Agrosoft"]);

    public async Task<DefinicionReporte?> GenerarAsync(TipoReporte tipo, DateOnly inicio, DateOnly fin, string unidad, CancellationToken cancellationToken = default)
    {
        if (Retardo > TimeSpan.Zero)
        {
            await Task.Delay(Retardo, cancellationToken);
        }

        return fin >= InicioDatos && inicio <= FinDatos ? Reportes[tipo] : null;
    }
}
