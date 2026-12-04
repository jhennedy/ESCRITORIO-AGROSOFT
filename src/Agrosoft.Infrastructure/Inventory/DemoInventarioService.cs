using Agrosoft.Core.Inventory;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Inventario SIMULADO en memoria con INITIAL_ITEMS de Inventario.tsx.
/// Se reemplazará por la API cuando el backend exponga el inventario.
/// </summary>
public sealed class DemoInventarioService : IInventarioService
{
    private readonly Lock _candado = new();
    private readonly List<ItemInventario> _items =
    [
        Insumo("in-1", "Fungicida cúprico", "Fungicidas", "Bodega principal", "Sólido", EstadoItem.Disponible, "Fungicida preventivo a base de cobre.", "Bolsa", 1, "kg", "g", 1000, 18, 18000, 2500, 5000, 42500),
        Insumo("in-2", "Abono orgánico compostado", "Fertilizantes", "Bodega principal", "Sólido", EstadoItem.Disponible, "Compost maduro para acondicionamiento del suelo.", "Bulto", 50, "kg", "g", 50000, 24, 1200000, 150000, 300000, 38000),
        Insumo("in-3", "Herbicida orgánico", "Herbicidas", "Cuarto frío", "Líquido", EstadoItem.Disponible, "Control natural de arvenses.", "Garrafa", 20, "L", "ml", 20000, 8, 160000, 20000, 50000, 126000),
        Insumo("in-4", "Semilla de frijol cargamento", "Semillas", "Cuarto frío", "Sólido", EstadoItem.BajoStock, "Semilla seleccionada de frijol cargamento.", "Bolsa", 5, "kg", "g", 5000, 3, 15000, 5000, 12000, 86000),
        Insumo("in-5", "Insecticida biológico", "Insecticidas", "Cuarto frío", "Líquido", EstadoItem.Agotado, "Control biológico de insectos chupadores.", "Botella", 1, "L", "ml", 1000, 2, 2000, 2000, 3000, 74500),
        Herramienta("he-1", "Guadaña a gasolina", "Herramienta motorizada", "Taller", EstadoItem.Disponible, "Guadaña profesional para mantenimiento de lotes.", 1, new DateOnly(2025, 8, 12), 2180000, 220000, 440, 143),
        Herramienta("he-2", "Bomba de espalda", "Herramientas de aplicación", "Taller", EstadoItem.Mantenimiento, "Bomba manual de 20 litros.", 2, new DateOnly(2026, 1, 20), 385000, 38000, 300, 92),
        Herramienta("he-3", "Tijera de poda profesional", "Herramientas manuales", "Bodega principal", EstadoItem.Disponible, "Tijera de corte de precisión.", 6, new DateOnly(2026, 3, 2), 165000, 15000, 500, 68),
    ];

    public Task<IReadOnlyList<ItemInventario>> ObtenerItemsAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ItemInventario>>(_items.ToList());
        }
    }

    public Task<ItemInventario?> ObtenerItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult(_items.FirstOrDefault(i => i.Id == itemId));
        }
    }

    public Task<ItemInventario> GuardarItemAsync(ItemInventario item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(item.Id))
            {
                var prefijo = item.EsInsumo ? "in" : "he";
                item = item with { Id = $"{prefijo}-{Guid.NewGuid():N}"[..11] };
            }

            var indice = _items.FindIndex(i => i.Id == item.Id);
            if (indice >= 0)
            {
                _items[indice] = item;
            }
            else
            {
                _items.Add(item);
            }

            return Task.FromResult(item);
        }
    }

    public Task EliminarItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _items.RemoveAll(i => i.Id == itemId);
            return Task.CompletedTask;
        }
    }

    private static ItemInventario Insumo(
        string id, string nombre, string categoria, string almacen, string material, EstadoItem estado, string descripcion,
        string presentacion, double cantidad, string unidad, string unidadUso, double factor,
        double stockPresentaciones, double stockUso, double reservado, double minimo, decimal precio) =>
        new(id, nombre, TipoItem.Insumo, categoria, "Agroinsumos del Huila", almacen, material, estado, descripcion,
            presentacion, cantidad, unidad, unidadUso, factor, stockPresentaciones, stockUso, reservado, minimo, precio);

    private static ItemInventario Herramienta(
        string id, string nombre, string categoria, string almacen, EstadoItem estado, string descripcion, double unidades,
        DateOnly fecha, decimal costo, decimal residual, double vidaUtil, double usadas) =>
        new(id, nombre, TipoItem.Herramienta, categoria, "Ferretería La Granja", almacen, "No aplica", estado, descripcion,
            "Unidad", 1, "und", "und", 1, unidades, unidades, 0, 0, 0,
            fecha, costo, residual, vidaUtil, usadas);
}
