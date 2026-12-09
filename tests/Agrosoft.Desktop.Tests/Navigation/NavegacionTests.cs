using Agrosoft.Core.Auth;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Common.ViewModels;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Dashboard;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Territory;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Tests.Navigation;

public class NavegacionTests
{
    private static (NavigationService Navegacion, ServiceProvider Proveedor) Crear(ISessionService sesion)
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(sesion);
        servicios.AddLogging();
        servicios.AddSingleton<IDashboardService, DemoDashboardService>();
        servicios.AddSingleton<IPermissionService, PermissionService>();
        servicios.AddSingleton<IPageFactory, PageFactory>();
        servicios.AddSingleton<INavigationService, NavigationService>();
        servicios.AddPagina<DashboardViewModel>(PageKey.Dashboard);
        var proveedor = servicios.BuildServiceProvider();
        return ((NavigationService)proveedor.GetRequiredService<INavigationService>(), proveedor);
    }

    [Fact]
    public void PageCatalog_DefineTodasLasPaginas()
    {
        foreach (var clave in Enum.GetValues<PageKey>())
        {
            Assert.Equal(clave, PageCatalog.Obtener(clave).Clave);
        }
    }

    [Fact]
    public void NavegarYVolver_MantieneElHistorial()
    {
        var (navegacion, proveedor) = Crear(Sesiones.Con(Rol.Administrador));
        using var _ = proveedor;
        var eventos = 0;
        navegacion.Navegado += (_, _) => eventos++;

        navegacion.NavegarA(PageKey.Dashboard);
        navegacion.NavegarA(PageKey.Inventario);
        navegacion.NavegarA(PageKey.Inventario); // Repetir la página actual no hace nada.

        Assert.Equal(PageKey.Inventario, navegacion.PaginaActual);
        Assert.IsType<ModuloPendienteViewModel>(navegacion.VistaActual);
        Assert.True(navegacion.PuedeVolver);
        Assert.Equal(2, eventos);

        navegacion.Volver();

        Assert.Equal(PageKey.Dashboard, navegacion.PaginaActual);
        Assert.IsType<DashboardViewModel>(navegacion.VistaActual);
        Assert.False(navegacion.PuedeVolver);
    }

    [Fact]
    public void Reiniciar_LimpiaPaginaEHistorial()
    {
        var (navegacion, proveedor) = Crear(Sesiones.Con(Rol.Administrador));
        using var _ = proveedor;
        navegacion.NavegarA(PageKey.Dashboard);
        navegacion.NavegarA(PageKey.Wiki);

        navegacion.Reiniciar();

        Assert.Null(navegacion.PaginaActual);
        Assert.Null(navegacion.VistaActual);
        Assert.False(navegacion.PuedeVolver);
    }

    [Theory]
    [InlineData(Rol.Aprendiz, PageKey.Ventas)]
    [InlineData(Rol.Tecnico, PageKey.Usuarios)]
    [InlineData(Rol.Administrador, PageKey.RolesPermisos)]
    public void PaginaSinPermiso_MuestraAccesoRestringido(Rol rol, PageKey pagina)
    {
        var (navegacion, proveedor) = Crear(Sesiones.Con(rol));
        using var _ = proveedor;

        navegacion.NavegarA(pagina);

        Assert.IsType<NoAccessViewModel>(navegacion.VistaActual);
    }

    [Fact]
    public void SinSesion_TodaPaginaEsAccesoRestringido()
    {
        var (navegacion, proveedor) = Crear(new SessionService());
        using var _ = proveedor;

        navegacion.NavegarA(PageKey.Dashboard);

        Assert.IsType<NoAccessViewModel>(navegacion.VistaActual);
    }

    [Fact]
    public void Sidebar_Aprendiz_SoloVeModulosPermitidosEnModoGeneral()
    {
        var sesion = Sesiones.Con(Rol.Aprendiz);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), new ContextoCultivoService(new DemoTerritorioService()), new WeakReferenceMessenger());

        var paginas = sidebar.Grupos.Concat(sidebar.Directos).Select(e => e.Pagina).ToList();

        Assert.Equal([PageKey.Unidades, PageKey.Inventario, PageKey.Cosechas, PageKey.Wiki], paginas);
        Assert.Equal([PageKey.Configuracion, PageKey.Perfil], sidebar.Inferiores.Select(e => e.Pagina));
    }

    [Fact]
    public void Sidebar_Administrador_VeFinanzasYUsuariosPeroNoRoles()
    {
        var sesion = Sesiones.Con(Rol.Administrador);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), new ContextoCultivoService(new DemoTerritorioService()), new WeakReferenceMessenger());

        var paginas = sidebar.Grupos.Select(e => e.Pagina).ToList();

        Assert.Contains(PageKey.Finanzas, paginas);
        Assert.Contains(PageKey.Usuarios, paginas);
        Assert.DoesNotContain(PageKey.RolesPermisos, paginas);
    }

    [Fact]
    public void Sidebar_MarcaComoActivaLaPaginaActual()
    {
        var sesion = Sesiones.Con(Rol.Administrador);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), new ContextoCultivoService(new DemoTerritorioService()), new WeakReferenceMessenger());

        navegacion.NavegarA(PageKey.Inventario);

        Assert.True(sidebar.Grupos.Single(e => e.Pagina == PageKey.Inventario).EstaActivo);
        Assert.False(sidebar.Dashboard.EstaActivo);
    }

    // Menú en modo general por rol, como Layout.tsx (GENERAL_GROUPS + DIRECT_NAV filtrados por canRole), más «Producción y
    // cosecha» y «Ventas» (excepción al prototipo pedida el 2026-12-09; el aprendiz no tiene permiso de ver Ventas).
    public static TheoryData<Rol, PageKey[]> MenuPorRol => new()
    {
        { Rol.Administrador, [PageKey.Unidades, PageKey.Inventario, PageKey.Cosechas, PageKey.Ventas, PageKey.Finanzas, PageKey.Usuarios, PageKey.Wiki, PageKey.Reportes] },
        { Rol.Tecnico, [PageKey.Unidades, PageKey.Inventario, PageKey.Cosechas, PageKey.Ventas, PageKey.Wiki, PageKey.Reportes] },
        { Rol.Aprendiz, [PageKey.Unidades, PageKey.Inventario, PageKey.Cosechas, PageKey.Wiki] },
    };

    [Theory]
    [MemberData(nameof(MenuPorRol))]
    public void Sidebar_CadaRolVeExactamenteSuMenuDelPrototipo(Rol rol, PageKey[] esperado)
    {
        var sesion = Sesiones.Con(rol);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), new ContextoCultivoService(new DemoTerritorioService()), new WeakReferenceMessenger());

        Assert.Equal(esperado, sidebar.Grupos.Concat(sidebar.Directos).Select(e => e.Pagina));
        Assert.Equal([PageKey.Configuracion, PageKey.Perfil], sidebar.Inferiores.Select(e => e.Pagina));
    }

    [Fact]
    public void NoAccess_UsaElTextoDelPrototipo()
    {
        var (navegacion, proveedor) = Crear(Sesiones.Con(Rol.Aprendiz));
        using var _ = proveedor;

        navegacion.NavegarA(PageKey.Ventas);

        var vista = Assert.IsType<NoAccessViewModel>(navegacion.VistaActual);
        Assert.Equal("Sin acceso", vista.Encabezado);
        Assert.Equal("Tu rol no tiene permisos para entrar a esta pantalla.", vista.Mensaje);
        Assert.Equal("Ventas", vista.Titulo);
    }

    // Modo cultivo (CROP_GROUPS de Layout.tsx): al elegir un cultivo cambian los grupos y desaparecen los accesos directos.
    public static TheoryData<Rol, PageKey[]> MenuCultivoPorRol => new()
    {
        { Rol.Administrador, [PageKey.Unidades, PageKey.Actividades, PageKey.Tratamientos, PageKey.Sensores, PageKey.Cosechas, PageKey.Ventas] },
        { Rol.Tecnico, [PageKey.Unidades, PageKey.Actividades, PageKey.Tratamientos, PageKey.Sensores, PageKey.Cosechas, PageKey.Ventas] },
        { Rol.Aprendiz, [PageKey.Unidades, PageKey.Actividades, PageKey.Tratamientos, PageKey.Sensores, PageKey.Cosechas] },
    };

    [Theory]
    [MemberData(nameof(MenuCultivoPorRol))]
    public async Task Sidebar_ConCultivoActivo_MuestraLosGruposDelCultivo(Rol rol, PageKey[] esperado)
    {
        var sesion = Sesiones.Con(rol);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        var contexto = new ContextoCultivoService(new DemoTerritorioService());
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), contexto, new WeakReferenceMessenger());

        Assert.True(await contexto.SeleccionarAsync("crop-1"));

        Assert.True(sidebar.EnModoCultivo);
        Assert.Equal(esperado, sidebar.Grupos.Select(e => e.Pagina));
        Assert.Empty(sidebar.Directos);
    }

    [Fact]
    public async Task Sidebar_TerritorioConCultivoActivo_VuelveAlModoGeneral()
    {
        var sesion = Sesiones.Con(Rol.Administrador);
        var (navegacion, proveedor) = Crear(sesion);
        using var _ = proveedor;
        var contexto = new ContextoCultivoService(new DemoTerritorioService());
        using var sidebar = new SidebarViewModel(navegacion, sesion, new PermissionService(), contexto, new WeakReferenceMessenger());
        await contexto.SeleccionarAsync("crop-2");

        sidebar.NavegarCommand.Execute(sidebar.Grupos.Single(e => e.Pagina == PageKey.Unidades));

        Assert.False(contexto.HayCultivoActivo);
        Assert.False(sidebar.EnModoCultivo);
        Assert.Equal([PageKey.Wiki, PageKey.Reportes], sidebar.Directos.Select(e => e.Pagina));
    }

    [Fact]
    public async Task ContextoCultivo_ResuelveUnidadLoteYSublote()
    {
        var contexto = new ContextoCultivoService(new DemoTerritorioService());

        Assert.True(await contexto.SeleccionarAsync("crop-1"));
        Assert.Equal(new ContextoCultivo("crop-1", "Fríjol", "1", "Pancoger", "lot-1", "Lote 1", "sub-1a", "Sublote 1A"), contexto.Actual);
        Assert.False(await contexto.SeleccionarAsync("no-existe"));
    }
}
