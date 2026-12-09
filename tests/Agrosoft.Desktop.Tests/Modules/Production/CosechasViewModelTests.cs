using Agrosoft.Core.Common;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Production.ViewModels;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Production;
using Agrosoft.Infrastructure.Sales;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Production;

/// <summary>Cosechas (Cosechas.tsx).</summary>
public class CosechasViewModelTests
{
    private sealed record Contexto(CosechasViewModel Pagina, DemoCosechasService Datos, DemoTerritorioService Territorio, DialogService Dialogos, NavegacionRegistrada Navegacion, Notificador Notificador);

    private static async Task<Contexto> CrearAsync(Rol rol, object? parametro = null, string? cultivoActivo = null)
    {
        var datos = new DemoCosechasService();
        var territorio = new DemoTerritorioService();
        var dialogos = new DialogService();
        var navegacion = new NavegacionRegistrada();
        var notificador = new Notificador();
        var contexto = new ContextoCultivoService(territorio);
        if (cultivoActivo is not null)
        {
            await contexto.SeleccionarAsync(cultivoActivo);
        }

        var pagina = new CosechasViewModel(datos, new DemoVentasService(), territorio, Sesiones.Con(rol), new PermissionService(), navegacion, dialogos, notificador, contexto);
        pagina.Inicializar(PageKey.Cosechas, parametro);
        await pagina.CargarAsync();
        return new(pagina, datos, territorio, dialogos, navegacion, notificador);
    }

    [Fact]
    public async Task Indicadores_YVendidoDisponible()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(("9", "1.600 kg", "4", "3"), (c.Pagina.Total, c.Pagina.ProduccionKg, c.Pagina.Excelentes, c.Pagina.EsteMes));
        Assert.False(c.Pagina.PuedeEditar);
        var maiz = c.Pagina.Filas.Single(f => f.Cosecha.Id == "LP-014");
        Assert.Equal(("85 kg", "115 kg", "Buena"), (maiz.VendidoTexto, maiz.DisponibleTexto, maiz.Calidad.Texto));
        var lechuga = c.Pagina.Filas.Single(f => f.Cosecha.Id == "3");
        Assert.Equal("0 kg", lechuga.DisponibleTexto);
    }

    [Fact]
    public async Task ConCultivoActivo_SoloSusCosechas()
    {
        var c = await CrearAsync(Rol.Tecnico, cultivoActivo: "crop-1");

        Assert.Equal(["LP-012"], c.Pagina.Filas.Select(f => f.Cosecha.Id));
    }

    [Fact]
    public async Task EditarYEliminar()
    {
        var c = await CrearAsync(Rol.Administrador);

        c.Pagina.EditarCommand.Execute(c.Pagina.Filas[0]);
        var formulario = Assert.IsType<CosechaFormularioViewModel>(c.Dialogos.Actual);
        Assert.Equal(("Editar Cosecha", "Tomate Cherry"), (formulario.TituloModal, formulario.Cultivo));
        formulario.Cantidad = "0";
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.NotNull(formulario.Error);
        formulario.Cantidad = "360";
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("360 kg", c.Pagina.Filas[0].Cantidad);
        Assert.Equal("Cosecha actualizada correctamente", c.Notificador.Mensaje);

        var eliminar = c.Pagina.EliminarCommand.ExecuteAsync(c.Pagina.Filas[0]);
        Assert.IsType<ConfirmacionViewModel>(c.Dialogos.Actual).ConfirmarCommand.Execute(null);
        await eliminar;
        Assert.Equal("8", c.Pagina.Total);
    }

    [Fact]
    public async Task CosechaPendiente_FinalizaElCultivoYVuelveAlDetalle()
    {
        var pendiente = new CosechaPendiente("crop-1", "Fríjol", "1", "Pancoger", "lot-1", "Lote 1", "sub-1a", "Sublote 1A");
        var c = await CrearAsync(Rol.Tecnico, pendiente);

        var formulario = Assert.IsType<CosechaFormularioViewModel>(c.Dialogos.Actual);
        Assert.True(formulario.HayPendiente && formulario.Bloqueado);
        Assert.Equal(("Fríjol", "Pancoger · Lote 1 · Sublote 1A"), (formulario.Cultivo, formulario.UbicacionPendiente));
        formulario.Cantidad = "80";
        formulario.Responsable = "Laura Gómez";
        await formulario.GuardarCommand.ExecuteAsync(null);

        var cultivo = (await c.Territorio.ObtenerCultivosAsync("1")).Single(x => x.Id == "crop-1");
        Assert.Equal(EstadoCultivo.Finalizado, cultivo.Estado);
        Assert.Equal("Cultivo finalizado y cosecha registrada", c.Notificador.Mensaje);
        Assert.Equal(PageKey.DetalleUnidad, c.Navegacion.Pagina);
        Assert.Equal(new AbrirDetalleUnidad("1", PestanaDetalleUnidad.Cultivos), c.Navegacion.Parametro);
        var nueva = (await c.Datos.ObtenerCosechasAsync())[0];
        Assert.Equal(("crop-1", "sub-1a", 80d), (nueva.CultivoId, nueva.SubloteId, nueva.Cantidad));
    }

    [Fact]
    public async Task CancelarCosechaPendiente_VuelveALosCultivos()
    {
        var pendiente = new CosechaPendiente("crop-2", "Maíz", "1", "Pancoger", "lot-1", "Lote 1", "sub-1b", "Sublote 1B");
        var c = await CrearAsync(Rol.Administrador, pendiente);

        c.Dialogos.Cerrar();

        Assert.Equal(PageKey.DetalleUnidad, c.Navegacion.Pagina);
        Assert.Equal(EstadoCultivo.Activo, (await c.Territorio.ObtenerCultivosAsync("1")).Single(x => x.Id == "crop-2").Estado);
    }

    [Fact]
    public async Task SinPermisoDeVentas_MuestraLasCosechasSinVendidoNiDisponible()
    {
        var territorio = new DemoTerritorioService();
        var pagina = new CosechasViewModel(new DemoCosechasService(), new VentasSinPermiso(), territorio, Sesiones.Con(Rol.Aprendiz),
            new PermissionService(), new NavegacionRegistrada(), new DialogService(), new Notificador(), new ContextoCultivoService(territorio));
        pagina.Inicializar(PageKey.Cosechas, null);

        await pagina.CargarAsync();

        Assert.Equal("9", pagina.Total);
        var maiz = pagina.Filas.Single(f => f.Cosecha.Id == "LP-014");
        Assert.Equal(("—", "—"), (maiz.VendidoTexto, maiz.DisponibleTexto));
    }

    /// <summary>Como responde el backend al aprendiz: 403 en GET /ventas.</summary>
    private sealed class VentasSinPermiso : IVentasService
    {
        public Task<IReadOnlyList<Venta>> ObtenerVentasAsync(CancellationToken cancellationToken = default) =>
            throw new ServicioDatosException(ErroresDatos.SinPermiso);

        public Task<Venta> GuardarVentaAsync(Venta venta, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<ClienteComercial>> ObtenerClientesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ClienteComercial> GuardarClienteAsync(ClienteComercial cliente, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
