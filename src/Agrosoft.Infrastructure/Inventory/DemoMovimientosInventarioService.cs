using Agrosoft.Core.Inventory;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Movimientos SIMULADOS: el kárdex de ejemplo del prototipo (SupplyDetail de Inventario.tsx) para cualquier insumo, más
/// los movimientos registrados mientras la aplicación está abierta. Como en el prototipo, no cambia el stock.
/// </summary>
public sealed class DemoMovimientosInventarioService : IMovimientosInventarioService
{
    private readonly Lock _candado = new();
    private readonly List<RegistroMovimiento> _registrados = [];

    public Task<IReadOnlyList<RegistroMovimiento>> ObtenerMovimientosAsync(string itemId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            IReadOnlyList<RegistroMovimiento> filas =
            [
                .. _registrados.Where(r => r.ItemId == itemId).OrderByDescending(r => r.Fecha),
                new("demo-1", itemId, new DateTime(2026, 11, 8), TipoMovimientoInventario.Entrada, 4, 0, 0, "Compra", "Agroinsumos", "Bodega principal"),
                new("demo-2", itemId, new DateTime(2026, 11, 5), TipoMovimientoInventario.Salida, 0, 2500, 0, "Actividad de campo", "Bodega principal", "Pancoger"),
                new("demo-3", itemId, new DateTime(2026, 11, 2), TipoMovimientoInventario.Ajuste, 0, 500, 0, "Conteo físico", "Bodega principal", string.Empty),
            ];
            return Task.FromResult(filas);
        }
    }

    public Task RegistrarAsync(MovimientoInventario movimiento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimiento);
        lock (_candado)
        {
            _registrados.Add(new RegistroMovimiento(
                $"mov-{_registrados.Count + 1}", movimiento.ItemId, DateTime.Now, movimiento.Tipo, movimiento.Presentaciones, 0,
                (movimiento.CostoUnitarioPresentacion ?? 0) * (decimal)movimiento.Presentaciones, movimiento.Descripcion,
                movimiento.AlmacenOrigen ?? string.Empty, movimiento.AlmacenDestino ?? string.Empty));
        }

        return Task.CompletedTask;
    }
}
