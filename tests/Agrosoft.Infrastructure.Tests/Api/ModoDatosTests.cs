using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Inventory;
using Agrosoft.Infrastructure.Territory;
using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Users;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Infrastructure.Tests.Api;

/// <summary>Selección entre datos simulados y API real por configuración.</summary>
public class ModoDatosTests
{
    private static ServiceProvider Construir(string modo, string proveedor)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:Modo"] = modo,
                ["Auth:Proveedor"] = proveedor,
                ["Api:BaseUrl"] = "http://localhost:3000/",
            })
            .Build();
        return new ServiceCollection().AddAgrosoftInfrastructure(configuracion).BuildServiceProvider();
    }

    [Fact]
    public void ModoSimulado_UsaDatosDeDemostracion()
    {
        using var proveedor = Construir("Simulado", "Mock");
        var origen = proveedor.GetRequiredService<IOrigenDatos>();

        Assert.IsType<DemoUsuariosService>(proveedor.GetRequiredService<IUsuariosService>());
        Assert.False(origen.ModoApi);
        Assert.True(origen.EsSimulado(typeof(IUsuariosService)));
    }

    [Fact]
    public void ModoApi_UsaLaApiEnLosModulosConectados_YMarcaElRestoComoDemostracion()
    {
        using var proveedor = Construir("Api", "Api");
        var origen = proveedor.GetRequiredService<IOrigenDatos>();

        Assert.IsType<ApiUsuariosService>(proveedor.GetRequiredService<IUsuariosService>());
        Assert.True(origen.ModoApi);
        Assert.False(origen.EsSimulado(typeof(IUsuariosService)));
        Assert.IsType<ApiPerfilService>(proveedor.GetRequiredService<IPerfilService>());
        Assert.False(origen.EsSimulado(typeof(IPerfilService)));
        Assert.IsType<Agrosoft.Infrastructure.Auth.ApiRegistroCuentasService>(proveedor.GetRequiredService<Agrosoft.Core.Auth.IRegistroCuentasService>());
        Assert.IsType<Agrosoft.Infrastructure.Auth.ApiRecuperacionContrasenaService>(proveedor.GetRequiredService<Agrosoft.Core.Auth.IRecuperacionContrasenaService>());
        Assert.IsType<ApiTerritorioService>(proveedor.GetRequiredService<ITerritorioService>());
        Assert.False(origen.EsSimulado(typeof(ITerritorioService)));

        Assert.IsType<ApiInventarioService>(proveedor.GetRequiredService<IInventarioService>());
        Assert.IsType<ApiReservasInventarioService>(proveedor.GetRequiredService<IReservasInventarioService>());
        Assert.IsType<ApiMovimientosInventarioService>(proveedor.GetRequiredService<IMovimientosInventarioService>());
        Assert.False(origen.EsSimulado(typeof(IInventarioService)));
        Assert.IsType<Agrosoft.Infrastructure.Activities.ApiActividadesService>(proveedor.GetRequiredService<Agrosoft.Core.Activities.IActividadesService>());
        Assert.IsType<Agrosoft.Infrastructure.Activities.ApiTareasService>(proveedor.GetRequiredService<Agrosoft.Core.Territory.ITareasService>());
        Assert.False(origen.EsSimulado(typeof(Agrosoft.Core.Activities.IActividadesService)));
        Assert.False(origen.EsSimulado(typeof(Agrosoft.Core.Territory.ITareasService)));

        // El Dashboard ya se arma con datos reales (era el último módulo de demostración).
        Assert.IsType<Agrosoft.Infrastructure.Dashboard.ApiDashboardService>(proveedor.GetRequiredService<Agrosoft.Core.Dashboard.IDashboardService>());
        Assert.False(origen.EsSimulado(typeof(Agrosoft.Core.Dashboard.IDashboardService)));

        // Lo que no es un servicio de datos (sesión, permisos…) nunca se marca como demostración.
        Assert.False(origen.EsSimulado(typeof(Agrosoft.Core.Auth.ISessionService)));
    }

    [Fact]
    public void ModoApi_ConLoginSimulado_SeRechazaAlIniciar()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Construir("Api", "Mock"));

        Assert.Contains("Auth:Proveedor", ex.Message, StringComparison.Ordinal);
    }
}
