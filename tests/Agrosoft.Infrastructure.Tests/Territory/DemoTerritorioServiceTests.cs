using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Infrastructure.Tests.Territory;

/// <summary>Reglas de eliminación con dependencias de DetalleUnidad.tsx (dependencyError).</summary>
public class DemoTerritorioServiceTests
{
    private readonly DemoTerritorioService _servicio = new();

    [Fact]
    public async Task UnidadConLotes_NoSePuedeEliminar()
    {
        var resultado = await _servicio.EliminarUnidadAsync("1");

        Assert.False(resultado.EsExitoso);
        Assert.Equal("La unidad no se puede eliminar porque tiene 3 lotes. Elimina o mueve primero esos registros.", resultado.Error!.Mensaje);
    }

    [Fact]
    public async Task LoteConSublotes_IndicaLasDependencias()
    {
        var resultado = await _servicio.EliminarLoteAsync("lot-1");

        Assert.False(resultado.EsExitoso);
        Assert.StartsWith("El lote no se puede eliminar porque tiene 2 sublotes", resultado.Error!.Mensaje);
        Assert.EndsWith("Elimina o mueve primero esos registros.", resultado.Error.Mensaje);
    }

    [Fact]
    public async Task CultivoConActividades_NoSePuedeEliminar()
    {
        var resultado = await _servicio.EliminarCultivoAsync("crop-1");

        Assert.False(resultado.EsExitoso);
        Assert.Contains("actividades", resultado.Error!.Mensaje, StringComparison.Ordinal);
        Assert.Contains(await _servicio.ObtenerCultivosAsync("1"), c => c.Id == "crop-1");
    }

    [Fact]
    public async Task GuardarUnidadNueva_AsignaIdYLaAgrega()
    {
        var unidades = await _servicio.ObtenerUnidadesAsync();
        var nueva = unidades[0] with { Id = string.Empty, Nombre = "Aromáticas" };

        var guardada = await _servicio.GuardarUnidadAsync(nueva);

        Assert.False(string.IsNullOrEmpty(guardada.Id));
        Assert.Equal(guardada, await _servicio.ObtenerUnidadAsync(guardada.Id));
    }
}
