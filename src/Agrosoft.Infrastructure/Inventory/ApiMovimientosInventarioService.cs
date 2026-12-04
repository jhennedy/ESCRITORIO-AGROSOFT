using System.Globalization;
using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Movimientos de inventario contra la API NestJS. POST /movimientos-insumos registra el movimiento y actualiza el stock
/// del insumo (entrada suma, salida resta lo disponible, ajuste fija el stock contado, traslado cambia de almacén);
/// el usuario lo toma el backend del JWT. Contrato en docs/api/inventario.md.
/// </summary>
public sealed class ApiMovimientosInventarioService(IApiClient api) : IMovimientosInventarioService
{
    public async Task<IReadOnlyList<RegistroMovimiento>> ObtenerMovimientosAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (!InsumoMapper.EsId(itemId))
        {
            return [];
        }

        var movimientos = api.GetAsync<List<MovimientoInsumoApiDto>>(ApiEndpoints.MovimientosDeInsumo(itemId), cancellationToken);
        var catalogos = CatalogosApi.CargarAsync(api, cancellationToken);
        await Task.WhenAll(movimientos, catalogos);

        return movimientos.Result
            .Where(m => !string.IsNullOrEmpty(m.Id) && (m.InsumoId is null || m.InsumoId == itemId))
            .Select(m => new RegistroMovimiento(
                m.Id!,
                itemId,
                m.CreatedAt?.LocalDateTime ?? DateTime.MinValue,
                LeerTipo(m.Tipo),
                m.CantidadPresentacion ?? 0,
                m.CantidadUso ?? 0,
                m.CostoTotal ?? 0,
                m.Descripcion ?? string.Empty,
                catalogos.Result.NombreAlmacen(m.AlmacenOrigenId),
                catalogos.Result.NombreAlmacen(m.AlmacenDestinoId)))
            .OrderByDescending(m => m.Fecha)
            .ToList();
    }

    public async Task RegistrarAsync(MovimientoInventario movimiento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimiento);
        var catalogos = await CatalogosApi.CargarAsync(api, cancellationToken);
        var cuerpo = new CrearMovimientoRequestDto(
            InsumoMapper.LeerId(movimiento.ItemId, "insumo"),
            CodigoTipo(movimiento.Tipo),
            Math.Max(0, movimiento.Presentaciones),
            movimiento.CostoUnitarioPresentacion is > 0 ? movimiento.CostoUnitarioPresentacion : null,
            string.IsNullOrWhiteSpace(movimiento.Descripcion) ? null : movimiento.Descripcion.Trim(),
            InsumoMapper.EsId(movimiento.ActividadId) ? int.Parse(movimiento.ActividadId!, CultureInfo.InvariantCulture) : null,
            catalogos.IdAlmacenOpcional(movimiento.AlmacenOrigen),
            catalogos.IdAlmacenOpcional(movimiento.AlmacenDestino));
        await api.EnviarAsync(HttpMethod.Post, ApiEndpoints.MovimientosInsumos, cuerpo, cancellationToken);
    }

    internal static string CodigoTipo(TipoMovimientoInventario tipo) => tipo switch
    {
        TipoMovimientoInventario.Salida => "SALIDA",
        TipoMovimientoInventario.Ajuste => "AJUSTE",
        TipoMovimientoInventario.Traslado => "TRASLADO",
        _ => "ENTRADA",
    };

    internal static TipoMovimientoInventario LeerTipo(string? tipo) => (tipo ?? string.Empty).ToUpperInvariant() switch
    {
        "SALIDA" => TipoMovimientoInventario.Salida,
        "AJUSTE" => TipoMovimientoInventario.Ajuste,
        "TRASLADO" => TipoMovimientoInventario.Traslado,
        _ => TipoMovimientoInventario.Entrada,
    };
}
