namespace Agrosoft.Core.Inventory;

/// <summary>Tipo de ítem del inventario (ItemType de Inventario.tsx).</summary>
public enum TipoItem
{
    Insumo,
    Herramienta,
    Activo,
}

/// <summary>Estado registrado del ítem (ItemStatus de Inventario.tsx).</summary>
public enum EstadoItem
{
    Disponible,
    BajoStock,
    Agotado,
    Mantenimiento,
    Activo,
    Inactivo,
    DeBaja,
}

/// <summary>
/// Insumo, herramienta o activo del inventario (InventoryItem del prototipo).
/// Los insumos se compran por presentación (bolsa de 1 kg) y se consumen en unidad de uso (g):
/// <see cref="FactorConversion"/> unidades de uso por presentación. Las herramientas y activos se cuentan por unidad
/// y llevan los datos de adquisición y depreciación.
/// </summary>
public sealed record ItemInventario(
    string Id,
    string Nombre,
    TipoItem Tipo,
    string Categoria,
    string Proveedor,
    string Almacen,
    string TipoMaterial,
    EstadoItem Estado,
    string Descripcion,
    string Presentacion,
    double CantidadPresentacion,
    string UnidadPresentacion,
    string UnidadUso,
    double FactorConversion,
    double StockPresentaciones,
    double StockUso,
    double Reservado,
    double Minimo,
    decimal PrecioPresentacion,
    DateOnly? FechaAdquisicion = null,
    decimal? CostoAdquisicion = null,
    decimal? ValorResidual = null,
    double? VidaUtilHoras = null,
    double? HorasUsadas = null,
    decimal? CostoUnitarioAdquisicion = null,
    bool DepreciarPorHoras = false,
    DateOnly? FechaMantenimiento = null,
    DateOnly? FechaBaja = null)
{
    public bool EsInsumo => Tipo == TipoItem.Insumo;

    /// <summary>Stock en unidad de uso menos lo reservado por actividades.</summary>
    public double Disponible => StockUso - Reservado;

    /// <summary>Valor en inventario: presentaciones × precio (insumo) o costo de adquisición (herramienta o activo).</summary>
    public decimal Valor => EsInsumo ? (decimal)StockPresentaciones * PrecioPresentacion : CostoAdquisicion ?? 0;

    /// <summary>Estado que muestra la tabla (itemStatus): Inactivo, De baja, Bajo mínimo o Activo.</summary>
    public string EstadoMostrado => Estado switch
    {
        EstadoItem.Inactivo => "Inactivo",
        EstadoItem.DeBaja => "De baja",
        _ when EsInsumo && Disponible <= Minimo => "Bajo mínimo",
        _ => "Activo",
    };
}

/// <summary>Insumos, herramientas y activos (módulo Inventario).</summary>
public interface IInventarioService
{
    Task<IReadOnlyList<ItemInventario>> ObtenerItemsAsync(CancellationToken cancellationToken = default);

    Task<ItemInventario?> ObtenerItemAsync(string itemId, CancellationToken cancellationToken = default);

    Task<ItemInventario> GuardarItemAsync(ItemInventario item, CancellationToken cancellationToken = default);

    Task EliminarItemAsync(string itemId, CancellationToken cancellationToken = default);
}

/// <summary>Insumo apartado para una actividad programada o en curso (fila de "Insumos reservados").</summary>
public sealed record ReservaInsumo(
    string Nombre,
    double Reservado,
    double Stock,
    string Unidad,
    string Almacen,
    string Actividad,
    string Responsable,
    DateOnly Fecha,
    string Estado,
    decimal ValorReservado,
    string? ActividadId = null,
    string? ItemId = null)
{
    public double Disponible => Stock - Reservado;
}

/// <summary>Herramienta ocupada durante una actividad (fila de "Herramientas ocupadas").</summary>
public sealed record ReservaHerramienta(
    string Nombre,
    int Ocupadas,
    int Total,
    double Horas,
    string Almacen,
    string Actividad,
    string Responsable,
    DateOnly Fecha,
    string Estado,
    string? ActividadId = null)
{
    public int Libres => Total - Ocupadas;
}

/// <summary>
/// Registro de un catálogo de Inventario (categoría, proveedor o almacén). Detalle: tipo de la categoría ("Insumo" o
/// "Herramienta") o ubicación del almacén. Id: identificador en el servidor (null en datos simulados o si aún no se guardó).
/// </summary>
public sealed record EntradaCatalogo(string Nombre, string Detalle, string Descripcion, string? Id = null);

/// <summary>Catálogos administrables de Inventario.</summary>
public enum TipoCatalogo
{
    Categoria,
    Proveedor,
    Almacen,
}

/// <summary>Reservas y catálogos del inventario.</summary>
public interface IReservasInventarioService
{
    Task<IReadOnlyList<ReservaInsumo>> ObtenerReservasInsumosAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReservaHerramienta>> ObtenerReservasHerramientasAsync(CancellationToken cancellationToken = default);

    /// <summary>Aparta insumos y herramientas para una actividad (al programarla en Actividades).</summary>
    Task ReservarAsync(IEnumerable<ReservaInsumo> insumos, IEnumerable<ReservaHerramienta> herramientas, CancellationToken cancellationToken = default);

    /// <summary>Libera las reservas de una actividad (al completarla, releaseActivityReservations).</summary>
    Task LiberarActividadAsync(string actividadId, CancellationToken cancellationToken = default);

    /// <summary>Actualiza el estado ("Reservado" o "En uso") de las reservas de una actividad.</summary>
    Task CambiarEstadoActividadAsync(string actividadId, string estado, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EntradaCatalogo>> ObtenerCatalogoAsync(TipoCatalogo tipo, CancellationToken cancellationToken = default);

    /// <summary>Guarda el catálogo completo y devuelve las entradas tal como quedaron (con su identificador).</summary>
    Task<IReadOnlyList<EntradaCatalogo>> GuardarCatalogoAsync(TipoCatalogo tipo, IReadOnlyList<EntradaCatalogo> entradas, CancellationToken cancellationToken = default);
}

/// <summary>Tipo de movimiento de inventario (TipoMovimientoInsumoEnum del backend).</summary>
public enum TipoMovimientoInventario
{
    Entrada,
    Salida,
    Ajuste,
    Traslado,
}

/// <summary>
/// Movimiento de un insumo. Cantidad en presentaciones (bultos, bolsas…). En un ajuste, la cantidad es el nuevo stock
/// contado. Los almacenes van por nombre del catálogo.
/// </summary>
public sealed record MovimientoInventario(
    string ItemId,
    TipoMovimientoInventario Tipo,
    double Presentaciones,
    decimal? CostoUnitarioPresentacion,
    string Descripcion,
    string? AlmacenOrigen = null,
    string? AlmacenDestino = null,
    string? ActividadId = null);

/// <summary>Fila del kardex de un insumo (movimiento ya registrado).</summary>
public sealed record RegistroMovimiento(
    string Id,
    string ItemId,
    DateTime Fecha,
    TipoMovimientoInventario Tipo,
    double Presentaciones,
    double CantidadUso,
    decimal CostoTotal,
    string Descripcion,
    string AlmacenOrigen,
    string AlmacenDestino);

/// <summary>Movimientos de inventario: entradas, salidas, ajustes y traslados que cambian el stock.</summary>
public interface IMovimientosInventarioService
{
    Task<IReadOnlyList<RegistroMovimiento>> ObtenerMovimientosAsync(string itemId, CancellationToken cancellationToken = default);

    Task RegistrarAsync(MovimientoInventario movimiento, CancellationToken cancellationToken = default);
}
