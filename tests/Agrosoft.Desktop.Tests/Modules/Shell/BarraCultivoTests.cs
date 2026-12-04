using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Territory;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Tests.Modules.Shell;

/// <summary>Barra del cultivo activo (Layout.tsx + CONTEXT_PAGES de activeContext.ts).</summary>
public class BarraCultivoTests
{
    private static (NavigationService Navegacion, ContextoCultivoService Contexto) Crear()
    {
        var navegacion = (NavigationService)new ServiceCollection()
            .AddSingleton<ISessionService>(Sesiones.Con(Rol.Administrador))
            .AddSingleton<IPermissionService, PermissionService>()
            .AddSingleton<IPageFactory, PageFactory>()
            .AddSingleton<INavigationService, NavigationService>()
            .BuildServiceProvider()
            .GetRequiredService<INavigationService>();
        return (navegacion, new ContextoCultivoService(new DemoTerritorioService()));
    }

    [Fact]
    public async Task SeMuestraSoloConCultivoActivoEnPaginasDeCampo()
    {
        var (navegacion, contexto) = Crear();
        using var barra = new BarraCultivoViewModel(navegacion, contexto);

        navegacion.NavegarA(PageKey.Actividades);
        Assert.False(barra.EsVisible);

        await contexto.SeleccionarAsync("crop-1");
        Assert.True(barra.EsVisible);
        Assert.Equal("Unidad: Pancoger · Lote: Lote 1 · Sublote: Sublote 1A · Cultivo: Fríjol", barra.Texto);

        navegacion.NavegarA(PageKey.Inventario);
        Assert.False(barra.EsVisible);
    }

    [Fact]
    public async Task CambiarCultivo_QuitaElCultivoYVuelveAUnidades()
    {
        var (navegacion, contexto) = Crear();
        using var barra = new BarraCultivoViewModel(navegacion, contexto);
        await contexto.SeleccionarAsync("crop-2");
        navegacion.NavegarA(PageKey.Cosechas);

        barra.CambiarCultivoCommand.Execute(null);

        Assert.False(contexto.HayCultivoActivo);
        Assert.Equal(PageKey.Unidades, navegacion.PaginaActual);
        Assert.False(barra.EsVisible);
    }
}
