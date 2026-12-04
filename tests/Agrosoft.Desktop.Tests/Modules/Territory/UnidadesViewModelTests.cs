using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Territory;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Tests.Modules.Territory;

/// <summary>Unidades productivas (UnidadesProductivas.tsx).</summary>
public class UnidadesViewModelTests
{
    private sealed record Contexto(UnidadesViewModel Pagina, INavigationService Navegacion, Notificador Avisos, DemoTerritorioService Datos);

    private static Contexto Crear(Rol rol, OrigenDatos? origen = null)
    {
        var sesion = Sesiones.Con(rol);
        var navegacion = new ServiceCollection()
            .AddSingleton<ISessionService>(sesion)
            .AddSingleton<IPermissionService, PermissionService>()
            .AddSingleton<IPageFactory, PageFactory>()
            .AddSingleton<INavigationService, NavigationService>()
            .BuildServiceProvider()
            .GetRequiredService<INavigationService>();
        var datos = new DemoTerritorioService();
        var avisos = new Notificador();
        return new(new UnidadesViewModel(datos, sesion, new PermissionService(), navegacion, avisos, origen), navegacion, avisos, datos);
    }

    [Fact]
    public async Task Cargar_MuestraLasUnidadesConLosTextosDelPrototipo()
    {
        var c = Crear(Rol.Administrador);

        await c.Pagina.CargarAsync();

        Assert.Equal(["Pancoger", "Frutales", "Hortalizas", "Café"], c.Pagina.Unidades.Select(u => u.Nombre));
        var pancoger = c.Pagina.Unidades[0];
        Assert.Equal("3 lotes · 4 sublotes", pancoger.Lotes);
        Assert.Equal("2 cultivos activos", pancoger.Cultivos);
        Assert.Equal("1,82 ha", pancoger.Area);
        Assert.StartsWith("Responsable: ", pancoger.Responsable, StringComparison.Ordinal);
        Assert.False(c.Pagina.NoHayUnidades);
    }

    [Theory]
    [InlineData(Rol.Administrador, true)]
    [InlineData(Rol.Tecnico, true)]
    [InlineData(Rol.Aprendiz, false)]
    public void SoloAdministradorYTecnicoPuedenCrearUnidades(Rol rol, bool puede) =>
        Assert.Equal(puede, Crear(rol).Pagina.PuedeCrear);

    [Fact]
    public async Task NuevaUnidad_SinDatos_MuestraErroresYNoGuarda()
    {
        var c = Crear(Rol.Tecnico);
        await c.Pagina.NuevaUnidadCommand.ExecuteAsync(null);
        var formulario = Assert.IsType<UnidadFormularioViewModel>(c.Pagina.Formulario);

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.NotNull(formulario.ErrorNombre);
        Assert.NotNull(formulario.ErrorResponsable);
        Assert.Same(formulario, c.Pagina.Formulario);
        Assert.Equal(4, (await c.Datos.ObtenerUnidadesAsync()).Count);
    }

    [Fact]
    public async Task NuevaUnidad_GuardaAvisaYAbreElDetalle()
    {
        var c = Crear(Rol.Administrador);
        await c.Pagina.NuevaUnidadCommand.ExecuteAsync(null);
        var formulario = c.Pagina.Formulario!;
        formulario.Nombre = "  Aromáticas ";
        formulario.ResponsableId = "4";
        formulario.Estado = EstadoUnidad.Inactiva;

        await formulario.GuardarCommand.ExecuteAsync(null);

        var nueva = Assert.Single(await c.Datos.ObtenerUnidadesAsync(), u => u.Nombre == "Aromáticas");
        Assert.Equal("Patricia Ruiz", nueva.Responsable);
        Assert.Equal(EstadoUnidad.Inactiva, nueva.Estado);
        Assert.Equal("Unidad productiva guardada correctamente.", c.Avisos.Mensaje);
        Assert.Equal(PageKey.DetalleUnidad, c.Navegacion.PaginaActual);
    }

    [Fact]
    public async Task NuevaUnidad_ConDatosReales_NoDiceQueSeGuardoLocalmente()
    {
        // Territorio conectado a la API: el registro queda en PostgreSQL, no en memoria.
        var origen = new OrigenDatos(true, [typeof(ITerritorioService)], [typeof(ITerritorioService)]);
        var c = Crear(Rol.Administrador, origen);
        await c.Pagina.NuevaUnidadCommand.ExecuteAsync(null);
        var formulario = c.Pagina.Formulario!;
        formulario.Nombre = "Aromáticas";
        formulario.ResponsableId = "4";

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Unidad productiva guardada correctamente.", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task Cancelar_VuelveALasTarjetas()
    {
        var c = Crear(Rol.Administrador);
        await c.Pagina.NuevaUnidadCommand.ExecuteAsync(null);

        c.Pagina.Formulario!.CancelarCommand.Execute(null);

        Assert.Null(c.Pagina.Formulario);
    }

    [Fact]
    public void Aprendiz_NoPuedeAbrirElFormulario()
    {
        var c = Crear(Rol.Aprendiz);

        c.Pagina.NuevaUnidadCommand.Execute(null);

        Assert.Null(c.Pagina.Formulario);
    }
}
