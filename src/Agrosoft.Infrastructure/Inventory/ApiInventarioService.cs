using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Insumos, herramientas y maquinaria contra la API NestJS (tabla insumos de PostgreSQL).
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/inventario.md. El backend guarda categoría, proveedor y almacén por id; el escritorio los
/// muestra por nombre y los traduce con los catálogos del servidor. Los tres son obligatorios en la API.</para>
/// <para>Stock en unidad de uso, precio de uso y valor los recalcula el backend; el stock reservado lo administran las
/// actividades y nunca se envía desde aquí.</para>
/// </remarks>
public sealed class ApiInventarioService(IApiClient api) : IInventarioService
{
    public async Task<IReadOnlyList<ItemInventario>> ObtenerItemsAsync(CancellationToken cancellationToken = default)
    {
        var insumos = api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken);
        var catalogos = CatalogosApi.CargarAsync(api, cancellationToken);
        await Task.WhenAll(insumos, catalogos);
        return insumos.Result.Select(i => InsumoMapper.Mapear(i, catalogos.Result)).OfType<ItemInventario>().ToList();
    }

    public async Task<ItemInventario?> ObtenerItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (!InsumoMapper.EsId(itemId))
        {
            return null;
        }

        try
        {
            var insumo = api.GetAsync<InsumoApiDto>(ApiEndpoints.Insumo(itemId), cancellationToken);
            var catalogos = CatalogosApi.CargarAsync(api, cancellationToken);
            await Task.WhenAll(insumo, catalogos);
            return InsumoMapper.Mapear(insumo.Result, catalogos.Result);
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.NoEncontrado.Codigo)
        {
            return null;
        }
    }

    public async Task<ItemInventario> GuardarItemAsync(ItemInventario item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var catalogos = await CatalogosApi.CargarAsync(api, cancellationToken);
        var cuerpo = InsumoMapper.Cuerpo(item, catalogos);

        var dto = string.IsNullOrEmpty(item.Id)
            ? await api.PostAsync<InsumoApiDto>(ApiEndpoints.Insumos, cuerpo, cancellationToken)
            : await api.PutAsync<InsumoApiDto>(ApiEndpoints.Insumo(InsumoMapper.LeerId(item.Id, "ítem").ToString(System.Globalization.CultureInfo.InvariantCulture)), cuerpo, cancellationToken);

        var guardado = InsumoMapper.Mapear(dto, catalogos) ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);

        // La marca «depreciar por horas» no existe en el backend: se conserva la elegida en el formulario.
        return guardado with { DepreciarPorHoras = item.DepreciarPorHoras || guardado.DepreciarPorHoras };
    }

    public Task EliminarItemAsync(string itemId, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.Insumo(InsumoMapper.LeerId(itemId, "ítem").ToString(System.Globalization.CultureInfo.InvariantCulture)), cancellationToken: cancellationToken);
}
