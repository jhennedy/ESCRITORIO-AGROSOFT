using System.Reflection;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Production;
using Agrosoft.Core.Reports;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Reports;

namespace Agrosoft.Infrastructure.Tests.Reports;

/// <summary>Reportes calculados con los datos reales de Ventas, Cosechas, Inventario y Territorio.</summary>
public class ApiReportesServiceTests
{
    /// <summary>Servicio falso que solo responde los métodos que se le indican (los demás fallan).</summary>
    public class Falso<T> : DispatchProxy
        where T : class
    {
        private Dictionary<string, Func<object?[], object?>> _metodos = [];

        public static T Crear(Dictionary<string, Func<object?[], object?>> metodos)
        {
            var proxy = Create<T, Falso<T>>();
            ((Falso<T>)(object)proxy)._metodos = metodos;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? metodo, object?[]? args) =>
            _metodos.TryGetValue(metodo!.Name, out var f) ? f(args ?? []) : throw new InvalidOperationException($"No se esperaba {metodo.Name}");
    }

    private static Task<IReadOnlyList<TItem>> Lista<TItem>(params TItem[] items) => Task.FromResult<IReadOnlyList<TItem>>(items);

    private static readonly PuntoGeografico Punto = new(2.0, -75.0);

    private static Venta Venta(string id, DateOnly fecha, EstadoVenta estado, params LineaVenta[] lineas) => new(
        id, "F-" + id, "1", "Hortalizas", "Tomate", lineas.Sum(l => l.Cantidad), "kg", 0, lineas.Sum(l => l.Total), "Cliente", "1",
        fecha, fecha.ToDateTime(TimeOnly.MinValue), "Ana", estado, lineas, 0, 0, 0, 0, 0, []);

    private static LineaVenta Linea(string cultivo, double kg, decimal precio, decimal costo) =>
        new("1", cultivo, "Lote prod", cultivo, "Lote 1", "Buena", kg, precio, costo);

    private static Cosecha Cosecha(string cultivo, double cantidad, string medida, DateOnly fecha, string loteId) =>
        new("c" + cantidad, "u1", "Hortalizas", cultivo, cantidad, medida, fecha, "Ana", CalidadCosecha.Buena, string.Empty, loteId);

    private static ItemInventario Insumo(string id, string nombre, double stock, double minimo, decimal precio) => new(
        id, nombre, TipoItem.Insumo, "Abonos", "Prov", "Bodega", "Sólido", EstadoItem.Disponible, string.Empty, "Bulto", 1, "kg", "kg", 1,
        stock, stock, 0, minimo, precio);

    private static ApiReportesService Servicio() => new(
        Falso<ITerritorioService>.Crear(new()
        {
            ["ObtenerUnidadesAsync"] = _ => Lista(
                new UnidadProductiva("u1", "Hortalizas", "", null, "", EstadoUnidad.Activa, default, 1, 0, 1, 0.5),
                new UnidadProductiva("u2", "Pancoger", "", null, "", EstadoUnidad.Activa, default, 0, 0, 0, 0)),
            ["ObtenerLotesAsync"] = _ => Lista(new Lote("7", "u1", "Lote Norte", EstadoArea.Activo, "", [], 2000, Punto)),
        }),
        Falso<IVentasService>.Crear(new()
        {
            ["ObtenerVentasAsync"] = _ => Lista(
                Venta("1", new(2026, 12, 2), EstadoVenta.Pagada, Linea("Tomate", 10, 3000, 1000), Linea("Maíz", 5, 2000, 500)),
                Venta("2", new(2026, 12, 3), EstadoVenta.Anulada, Linea("Tomate", 100, 3000, 1000)),
                Venta("3", new(2026, 10, 1), EstadoVenta.Pagada, Linea("Tomate", 50, 3000, 1000))),
        }),
        Falso<ICosechasService>.Crear(new()
        {
            ["ObtenerCosechasAsync"] = _ => Lista(
                Cosecha("Tomate", 300, "kg", new(2026, 12, 1), "7"),
                Cosecha("Tomate", 0.1, "toneladas", new(2026, 12, 2), "7"),
                Cosecha("Tomate", 30, "cajas", new(2026, 12, 2), "7"),
                Cosecha("Tomate", 999, "kg", new(2026, 9, 1), "7")),
        }),
        Falso<IInventarioService>.Crear(new()
        {
            ["ObtenerItemsAsync"] = _ => Lista(Insumo("1", "Abono", 520, 300, 3800), Insumo("2", "Fungicida", 18, 25, 42500), Insumo("3", "Cal", 0, 10, 1000)),
        }),
        Falso<IMovimientosInventarioService>.Crear(new()
        {
            ["ObtenerMovimientosAsync"] = a => (string)a[0]! == "1"
                ? Lista(
                    new RegistroMovimiento("m1", "1", new DateTime(2026, 12, 1), TipoMovimientoInventario.Entrada, 600, 600, 0, "", "", ""),
                    new RegistroMovimiento("m2", "1", new DateTime(2026, 12, 2), TipoMovimientoInventario.Salida, 80, -80, 0, "", "", ""),
                    new RegistroMovimiento("m3", "1", new DateTime(2026, 8, 2), TipoMovimientoInventario.Entrada, 999, 999, 0, "", "", ""))
                : Lista<RegistroMovimiento>(),
        }));

    private static readonly DateOnly Inicio = new(2026, 12, 1);
    private static readonly DateOnly Fin = new(2026, 12, 31);

    [Fact]
    public async Task Las_unidades_vienen_de_Territorio()
    {
        Assert.Equal(["Hortalizas", "Pancoger"], await Servicio().ObtenerUnidadesProductivasAsync());
    }

    [Fact]
    public async Task Ventas_del_periodo_sin_anuladas_por_cultivo()
    {
        var r = Assert.IsType<DefinicionReporte>(await Servicio().GenerarAsync(TipoReporte.Ventas, Inicio, Fin, "todas"));

        Assert.Equal(["$ 40.000", "$ 12.500", "$ 27.500", "68,8 %", "15 kg"], r.Indicadores.Select(i => i.Valor));
        Assert.Equal(["Tomate", "Hortalizas", "10 kg", "$ 3.000", "$ 30.000", "$ 10.000", "$ 20.000", "66,7 %"], r.Filas[0].Celdas);
        Assert.Equal(("Total", true), (r.Filas[^1].Celdas[0], r.Filas[^1].EsTotal));
        Assert.Equal([100.0, 33.33], r.Barras.Select(b => Math.Round(b.Porcentaje, 2)));
    }

    [Fact]
    public async Task Sin_datos_en_el_periodo_o_la_unidad_no_hay_reporte()
    {
        var servicio = Servicio();

        Assert.Null(await servicio.GenerarAsync(TipoReporte.Ventas, new(2026, 1, 1), new(2026, 1, 31), "todas"));
        Assert.Null(await servicio.GenerarAsync(TipoReporte.Produccion, Inicio, Fin, "Pancoger"));
    }

    [Fact]
    public async Task Produccion_suma_kg_y_toneladas_y_lista_las_cajas_aparte()
    {
        var r = Assert.IsType<DefinicionReporte>(await Servicio().GenerarAsync(TipoReporte.Produccion, Inicio, Fin, "Hortalizas"));

        Assert.Equal(["400 kg", "1", "2.000 kg/ha", "—"], r.Indicadores.Select(i => i.Valor));
        Assert.Equal(["Tomate", "Lote Norte", "400 kg", "0,2 ha", "2.000 kg/ha", "—"], r.Filas[0].Celdas);
        Assert.Equal(["Tomate", "Lote Norte", "30 cajas", "0,2 ha", "—", "—"], r.Filas[1].Celdas);
        Assert.Equal(["Total", "1 lote", "400 kg", "0,2 ha", "2.000 kg/ha", "—"], r.Filas[^1].Celdas);
    }

    [Fact]
    public async Task Inventario_con_movimientos_del_periodo_y_alertas()
    {
        var r = Assert.IsType<DefinicionReporte>(await Servicio().GenerarAsync(TipoReporte.Inventario, Inicio, Fin, "todas"));

        Assert.Equal(["3", "$ 2.741.000", "600 kg", "80 kg", "2"], r.Indicadores.Select(i => i.Valor));
        Assert.Equal(["Abono", "520 kg", "600 kg", "80 kg", "$ 1.976.000", "Normal"], r.Filas[0].Celdas);
        Assert.Equal([TonoReporte.Normal, TonoReporte.Peligro, TonoReporte.Advertencia], r.Filas.Select(f => f.Tono));
        Assert.Equal("Cal", r.Filas[1].Celdas[0]);
    }
}
