using System.Globalization;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Production;
using Agrosoft.Core.Reports;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Territory;

namespace Agrosoft.Infrastructure.Reports;

/// <summary>
/// Reportes con los datos reales del backend. El backend no tiene un endpoint de reportes, así que se calculan en el
/// escritorio a partir de los servicios ya conectados: Ventas (<c>/ventas</c>), Cosechas (<c>/lotes-produccion</c>),
/// Inventario (<c>/insumos</c>, <c>/movimientos-insumos</c>) y Territorio (unidades y lotes, para el área).
/// </summary>
/// <remarks>
/// <para>Contrato y fórmulas en docs/api/reportes.md.</para>
/// <list type="bullet">
/// <item>Ventas: ventas del periodo que no están anuladas. Ingresos = cantidad × precio de cada línea; costo =
/// cantidad × costo por kg del lote de producción.</item>
/// <item>Producción: cosechas del periodo por cultivo y lote. Kg/ha usa el área del lote; las cosechas en cajas o
/// unidades se listan en su unidad y no entran en los kg. El backend no guarda el número de plantas: Kg/planta «—».</item>
/// <item>Inventario: insumos activos con su stock actual y valor; entradas y salidas del periodo desde el kardex.
/// El inventario no pertenece a una unidad productiva, así que el filtro de unidad no lo cambia.</item>
/// </list>
/// </remarks>
public sealed class ApiReportesService(
    ITerritorioService territorio,
    IVentasService ventas,
    ICosechasService cosechas,
    IInventarioService inventario,
    IMovimientosInventarioService movimientos) : IReportesService
{
    /// <summary>Valor del filtro «Todas las unidades» (ReportesViewModel.Todas).</summary>
    internal const string Todas = "todas";

    private static readonly CultureInfo Co = CultureInfo.GetCultureInfo("es-CO");

    public async Task<IReadOnlyList<string>> ObtenerUnidadesProductivasAsync(CancellationToken cancellationToken = default) =>
        (await territorio.ObtenerUnidadesAsync(cancellationToken))
            .Select(u => u.Nombre.Trim()).Where(n => n.Length > 0).Distinct().Order(StringComparer.CurrentCulture).ToList();

    public Task<DefinicionReporte?> GenerarAsync(TipoReporte tipo, DateOnly inicio, DateOnly fin, string unidad, CancellationToken cancellationToken = default) =>
        tipo switch
        {
            TipoReporte.Ventas => VentasAsync(inicio, fin, unidad, cancellationToken),
            TipoReporte.Produccion => ProduccionAsync(inicio, fin, unidad, cancellationToken),
            _ => InventarioAsync(inicio, fin, cancellationToken),
        };

    private static bool EsDeUnidad(string valor, string unidad) =>
        unidad == Todas || string.Equals(valor.Trim(), unidad.Trim(), StringComparison.CurrentCultureIgnoreCase);

    // ── Ventas ──

    private async Task<DefinicionReporte?> VentasAsync(DateOnly inicio, DateOnly fin, string unidad, CancellationToken cancellationToken)
    {
        var lista = (await ventas.ObtenerVentasAsync(cancellationToken))
            .Where(v => v.Estado != EstadoVenta.Anulada && v.Fecha >= inicio && v.Fecha <= fin && EsDeUnidad(v.Unidad, unidad))
            .ToList();
        var lineas = lista.SelectMany(v => v.Lineas.Select(l => (Venta: v, Linea: l))).ToList();
        if (lineas.Count == 0)
        {
            return null;
        }

        var grupos = lineas
            .GroupBy(x => (Cultivo: Nombre(x.Linea.Cultivo, x.Venta.Producto), Unidad: Nombre(x.Venta.Unidad, "—")))
            .Select(g => new
            {
                g.Key.Cultivo,
                g.Key.Unidad,
                Kg = g.Sum(x => x.Linea.Cantidad),
                Ingresos = g.Sum(x => x.Linea.Total),
                Costo = g.Sum(x => (decimal)x.Linea.Cantidad * x.Linea.CostoKg),
            })
            .OrderByDescending(g => g.Ingresos).ThenBy(g => g.Cultivo, StringComparer.CurrentCulture)
            .ToList();

        var kg = grupos.Sum(g => g.Kg);
        var ingresos = grupos.Sum(g => g.Ingresos);
        var costo = grupos.Sum(g => g.Costo);
        var maximo = grupos.Max(g => g.Ingresos);

        string[] Fila(string cultivo, string unidadTexto, double kgFila, decimal ingresosFila, decimal costoFila) =>
        [
            cultivo, unidadTexto, Kg(kgFila), kgFila > 0 ? Pesos(ingresosFila / (decimal)kgFila) : "—",
            Pesos(ingresosFila), Pesos(costoFila), Pesos(ingresosFila - costoFila), Margen(ingresosFila, costoFila),
        ];

        return new DefinicionReporte(
            "Rendimiento de ventas de cosechas",
            [
                new("Ingresos por ventas", Pesos(ingresos)), new("Costo de lo vendido", Pesos(costo)),
                new("Utilidad", Pesos(ingresos - costo)), new("Margen", Margen(ingresos, costo)), new("Kg vendidos", Kg(kg)),
            ],
            "Ingresos por cultivo", "Ventas facturadas en el periodo, sin ventas anuladas.",
            grupos.Select(g => new BarraReporte($"{g.Cultivo} · {g.Unidad}", Pesos(g.Ingresos), Porcentaje((double)g.Ingresos, (double)maximo))).ToList(),
            ["Cultivo", "Unidad productiva", "Kg vendidos", "Precio promedio / kg", "Ingresos", "Costo", "Utilidad", "Margen"],
            [
                .. grupos.Select(g => new FilaReporte(Fila(g.Cultivo, g.Unidad, g.Kg, g.Ingresos, g.Costo))),
                new FilaReporte(Fila("Total", unidad == Todas ? "Todas" : unidad, kg, ingresos, costo), EsTotal: true),
            ],
            "Utilidad = ingresos − costo de producción de los kg vendidos (costo unitario por kg del lote de producción).");
    }

    // ── Producción ──

    private async Task<DefinicionReporte?> ProduccionAsync(DateOnly inicio, DateOnly fin, string unidad, CancellationToken cancellationToken)
    {
        var lista = (await cosechas.ObtenerCosechasAsync(cancellationToken))
            .Where(c => c.Fecha >= inicio && c.Fecha <= fin && EsDeUnidad(c.Unidad, unidad))
            .ToList();
        if (lista.Count == 0)
        {
            return null;
        }

        // Lotes de las unidades con cosechas: nombre y área.
        var lotes = new Dictionary<string, Lote>();
        foreach (var unidadId in lista.Select(c => c.UnidadId).Where(id => !string.IsNullOrEmpty(id)).Distinct())
        {
            foreach (var lote in await territorio.ObtenerLotesAsync(unidadId, cancellationToken))
            {
                lotes[lote.Id] = lote;
            }
        }

        var grupos = lista
            .GroupBy(c => (Cultivo: Nombre(c.Cultivo, "Sin cultivo"), LoteId: c.LoteId ?? string.Empty, Medida: EnKg(c) is null ? c.UnidadMedida.Trim() : "kg"))
            .Select(g =>
            {
                var lote = lotes.GetValueOrDefault(g.Key.LoteId);
                var cantidad = g.Key.Medida == "kg" ? g.Sum(c => EnKg(c)!.Value) : g.Sum(c => c.Cantidad);
                return new
                {
                    g.Key.Cultivo,
                    Lote = lote?.Nombre ?? (g.Key.LoteId.Length > 0 ? $"Lote {g.Key.LoteId}" : "—"),
                    g.Key.LoteId,
                    g.Key.Medida,
                    Cantidad = cantidad,
                    AreaHa = lote?.AreaHa ?? 0,
                };
            })
            .OrderBy(g => g.Medida == "kg" ? 0 : 1).ThenByDescending(g => g.Cantidad)
            .ToList();

        var enKg = grupos.Where(g => g.Medida == "kg").ToList();
        var totalKg = enKg.Sum(g => g.Cantidad);
        var areaKg = enKg.Where(g => g.AreaHa > 0).GroupBy(g => g.LoteId).Sum(l => l.First().AreaHa);
        var kgConArea = enKg.Where(g => g.AreaHa > 0).Sum(g => g.Cantidad);
        var lotesProductivos = grupos.Select(g => g.LoteId).Where(id => id.Length > 0).Distinct().Count();
        var areaTotal = grupos.Where(g => g.AreaHa > 0).GroupBy(g => g.LoteId).Sum(l => l.First().AreaHa);
        var porCultivo = enKg.GroupBy(g => g.Cultivo).Select(c => (Cultivo: c.Key, Kg: c.Sum(x => x.Cantidad))).OrderByDescending(c => c.Kg).ToList();
        var maximo = porCultivo.Count > 0 ? porCultivo.Max(c => c.Kg) : 0;
        var unidadPorCultivo = lista.GroupBy(c => Nombre(c.Cultivo, "Sin cultivo")).ToDictionary(g => g.Key, g => Nombre(g.First().Unidad, "—"));

        return new DefinicionReporte(
            "Rendimiento de producción",
            [
                new("Total cosechado", Kg(totalKg)), new("Lotes productivos", lotesProductivos.ToString(Co)),
                new("Kg/ha promedio", areaKg > 0 ? $"{Numero(kgConArea / areaKg, 0)} kg/ha" : "—"), new("Kg/planta promedio", "—"),
            ],
            "Kg cosechados por cultivo", "Producción cosechada y registrada en el periodo seleccionado.",
            porCultivo.Select(c => new BarraReporte($"{c.Cultivo} · {unidadPorCultivo[c.Cultivo]}", Kg(c.Kg), Porcentaje(c.Kg, maximo))).ToList(),
            ["Cultivo", "Lote", "Kg cosechados", "Área (ha)", "Kg/ha", "Kg/planta"],
            [
                .. grupos.Select(g => new FilaReporte(
                [
                    g.Cultivo, g.Lote, g.Medida == "kg" ? Kg(g.Cantidad) : $"{Numero(g.Cantidad)} {g.Medida}",
                    g.AreaHa > 0 ? $"{Numero(g.AreaHa, 2)} ha" : "—",
                    g.Medida == "kg" && g.AreaHa > 0 ? $"{Numero(g.Cantidad / g.AreaHa, 0)} kg/ha" : "—", "—",
                ])),
                new FilaReporte(
                [
                    "Total", lotesProductivos == 1 ? "1 lote" : $"{lotesProductivos} lotes", Kg(totalKg),
                    areaTotal > 0 ? $"{Numero(areaTotal, 2)} ha" : "—", areaKg > 0 ? $"{Numero(kgConArea / areaKg, 0)} kg/ha" : "—", "—",
                ], EsTotal: true),
            ],
            "Kg/ha se calcula con el área del lote registrado en Territorio. Las cosechas en cajas o unidades se muestran en su "
            + "unidad y no suman a los kg. Kg/planta no se calcula porque los cultivos no registran el número de plantas.");
    }

    /// <summary>Cantidad en kg (toneladas × 1000), o null si la cosecha está en cajas o unidades.</summary>
    private static double? EnKg(Cosecha c) => c.UnidadMedida.Trim().ToLowerInvariant() switch
    {
        "" or "kg" or "kilogramos" => c.Cantidad,
        "t" or "ton" or "toneladas" => c.Cantidad * 1000,
        _ => null,
    };

    // ── Inventario ──

    private async Task<DefinicionReporte?> InventarioAsync(DateOnly inicio, DateOnly fin, CancellationToken cancellationToken)
    {
        var insumos = (await inventario.ObtenerItemsAsync(cancellationToken))
            .Where(i => i.EsInsumo && i.Estado is not (EstadoItem.Inactivo or EstadoItem.DeBaja))
            .OrderBy(i => i.Nombre, StringComparer.CurrentCulture)
            .ToList();
        if (insumos.Count == 0)
        {
            return null;
        }

        var filas = new List<(ItemInventario Item, double Entradas, double Salidas, string Estado, TonoReporte Tono)>();
        foreach (var item in insumos)
        {
            var kardex = (await movimientos.ObtenerMovimientosAsync(item.Id, cancellationToken))
                .Where(m => DateOnly.FromDateTime(m.Fecha) >= inicio && DateOnly.FromDateTime(m.Fecha) <= fin)
                .ToList();
            var entradas = kardex.Where(m => m.Tipo == TipoMovimientoInventario.Entrada).Sum(m => Math.Abs(m.CantidadUso));
            var salidas = kardex.Where(m => m.Tipo == TipoMovimientoInventario.Salida).Sum(m => Math.Abs(m.CantidadUso));
            var (estado, tono) = item.Disponible <= 0 ? ("Agotado", TonoReporte.Peligro)
                : item.Disponible <= item.Minimo ? ("Stock bajo", TonoReporte.Advertencia)
                : ("Normal", TonoReporte.Normal);
            filas.Add((item, entradas, salidas, estado, tono));
        }

        var unidades = insumos.Select(i => i.UnidadUso.Trim()).Distinct().ToList();
        string Total(Func<(ItemInventario Item, double Entradas, double Salidas, string Estado, TonoReporte Tono), double> valor, int movimientosTipo) =>
            unidades.Count == 1 ? $"{Numero(filas.Sum(valor))} {unidades[0]}" : $"{movimientosTipo.ToString(Co)} insumos";

        return new DefinicionReporte(
            "Inventario de insumos",
            [
                new("Total de insumos", insumos.Count.ToString(Co)), new("Valor del inventario", Pesos(insumos.Sum(i => i.Valor))),
                new("Entradas", Total(f => f.Entradas, filas.Count(f => f.Entradas > 0))),
                new("Salidas", Total(f => f.Salidas, filas.Count(f => f.Salidas > 0))),
                new("Insumos en alerta", filas.Count(f => f.Tono != TonoReporte.Normal).ToString(Co)),
            ],
            "Stock actual vs stock mínimo", "Nivel disponible de cada insumo al cierre del periodo.",
            filas.Select(f =>
            {
                // Escala de cada barra: el stock o 1,5 veces el mínimo, lo que sea mayor (la marca del mínimo queda visible).
                var escala = Math.Max(f.Item.Disponible, f.Item.Minimo * 1.5);
                return new BarraReporte(
                    f.Item.Nombre, $"{Numero(Math.Max(0, f.Item.Disponible))} / {Numero(f.Item.Minimo)} {f.Item.UnidadUso}",
                    Porcentaje(Math.Max(0, f.Item.Disponible), escala), f.Item.Minimo > 0 ? Porcentaje(f.Item.Minimo, escala) : null);
            }).ToList(),
            ["Insumo", "Stock actual", "Entradas", "Salidas", "Valor", "Estado"],
            filas.Select(f => new FilaReporte(
            [
                f.Item.Nombre, $"{Numero(f.Item.StockUso)} {f.Item.UnidadUso}", $"{Numero(f.Entradas)} {f.Item.UnidadUso}",
                $"{Numero(f.Salidas)} {f.Item.UnidadUso}", Pesos(f.Item.Valor), f.Estado,
            ], Tono: f.Tono)).ToList(),
            "Las alertas comparan el stock disponible (stock − reservado) con el stock mínimo configurado para cada insumo. "
            + "Las entradas y salidas son las del periodo; el stock y el valor son los actuales.");
    }

    // ── Formato (es-CO, como Reportes.tsx) ──

    private static string Nombre(string? valor, string siVacio) => string.IsNullOrWhiteSpace(valor) ? siVacio : valor.Trim();

    private static string Numero(double valor, int maxDecimales = 1) =>
        Math.Round(valor, maxDecimales).ToString(maxDecimales > 0 ? "#,##0." + new string('#', maxDecimales) : "#,##0", Co);

    private static string Kg(double valor) => $"{Numero(valor)} kg";

    private static string Pesos(decimal valor) => "$ " + Math.Round(valor).ToString("N0", Co);

    private static string Margen(decimal ingresos, decimal costo) =>
        ingresos > 0 ? $"{Numero((double)((ingresos - costo) / ingresos * 100))} %" : "—";

    private static double Porcentaje(double valor, double maximo) => maximo > 0 ? Math.Clamp(valor / maximo * 100, 0, 100) : 0;
}
