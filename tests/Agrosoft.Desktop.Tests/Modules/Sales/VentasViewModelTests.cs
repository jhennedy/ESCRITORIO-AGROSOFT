using Agrosoft.Core.Sales;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Sales.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Production;
using Agrosoft.Infrastructure.Sales;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Sales;

/// <summary>Comercial y Ventas: lista, clientes, nueva venta, detalle y factura.</summary>
public class VentasViewModelTests
{
    private static ContextoCultivoService SinCultivo() => new(new DemoTerritorioService());

    private static async Task<VentasViewModel> ListaAsync(Rol rol, DemoVentasService? datos = null, object? parametro = null)
    {
        var pagina = new VentasViewModel(datos ?? new DemoVentasService(), new DemoCosechasService(), Sesiones.Con(rol), new PermissionService(),
            new NavegacionRegistrada(), new Notificador(), SinCultivo());
        pagina.Inicializar(PageKey.Ventas, parametro);
        await pagina.CargarAsync();
        return pagina;
    }

    [Fact]
    public async Task Lista_IndicadoresYFiltros()
    {
        var pagina = await ListaAsync(Rol.Administrador);

        Assert.True(pagina.EsAdministrador);
        Assert.Equal(("$ 875.000,00", "$ 271.000,00", "$ 334.500,00", "210 kg"), (pagina.VentasMes, pagina.PorCobrar, pagina.Utilidad, pagina.KgVendidos));
        Assert.Equal(5, pagina.Filas.Count);
        pagina.FiltroEstado = nameof(EstadoVenta.PendientePago);
        Assert.Equal(["AGS-000125", "AGS-000126"], pagina.Filas.Select(f => f.Factura));
        pagina.FiltroEstado = VentasViewModel.Todos;
        pagina.MenuFechasAbierto = true;
        pagina.BorradorDesde = new DateTime(2026, 11, 8);
        pagina.AplicarFechasCommand.Execute(null);
        Assert.Equal(2, pagina.Filas.Count);
        Assert.True(pagina.FiltroFechaActivo);
    }

    [Fact]
    public async Task Clientes_NuevoClienteValidaYDeduceElTipo()
    {
        var pagina = await ListaAsync(Rol.Tecnico, parametro: PestanaVentas.Clientes);

        Assert.Equal(("Clientes", "Nuevo cliente"), (pagina.TituloPagina, pagina.TextoAccion));
        Assert.Equal(4, pagina.Clientes.Count);
        await pagina.GuardarClienteCommand.ExecuteAsync(null);
        Assert.NotNull(pagina.NuevoCliente.Error);
        pagina.NuevoCliente.Nombre = "Mercado Campesino";
        pagina.NuevoCliente.Identificacion = "900.555.111-2";
        await pagina.GuardarClienteCommand.ExecuteAsync(null);
        Assert.Equal(("NIT 900.555.111-2", "$ 0,00"), (pagina.Clientes[^1].Identificacion, pagina.Clientes[^1].Saldo));
    }

    [Fact]
    public async Task NuevaVenta_ValidaElDisponibleYGuarda()
    {
        var datos = new DemoVentasService();
        var navegacion = new NavegacionRegistrada();
        var pagina = new NuevaVentaViewModel(datos, new DemoCosechasService(), Sesiones.Con(Rol.Tecnico), navegacion, new Notificador(), SinCultivo());
        await pagina.CargarAsync();

        // Ejemplos del prototipo: tomate chonto (40 kg × 4.200) y pepino (20 kg × 2.500).
        Assert.Equal(2, pagina.Lineas.Count);
        Assert.Equal("$ 218.000,00", pagina.Total);
        Assert.True(pagina.EsValida);

        pagina.Lineas[1].Cantidad = "999";
        Assert.StartsWith("Supera el disponible", pagina.Lineas[1].ErrorCantidad);
        Assert.False(pagina.GuardarFacturaCommand.CanExecute(null));
        pagina.QuitarLineaCommand.Execute(pagina.Lineas[1]);
        Assert.True(pagina.EsValida);

        await pagina.GuardarPagoCommand.ExecuteAsync(null);
        var nueva = (await datos.ObtenerVentasAsync())[0];
        Assert.Equal(("AGS-000129", EstadoVenta.PendientePago, 168000m, "Carlos Mendoza"), (nueva.Factura, nueva.Estado, nueva.Total, nueva.Vendedor));
        Assert.Equal(PageKey.DetalleVenta, navegacion.Pagina);
        Assert.Equal(new AbrirVenta(nueva.Id, true), navegacion.Parametro);
    }

    [Fact]
    public async Task Detalle_PagosYAnulacion()
    {
        var datos = new DemoVentasService();
        var pagina = new DetalleVentaViewModel(datos, Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada());
        pagina.Inicializar(PageKey.DetalleVenta, "v-128");
        await pagina.CargarAsync();

        Assert.Equal(("Venta AGS-000128", "$ 139.000,00", "Pago parcial"), (pagina.TituloVenta, pagina.Saldo, pagina.Estado!.Texto));
        Assert.Equal("24/11/2026", pagina.Factura!.Vencimiento);
        pagina.Monto = "200000";
        await pagina.GuardarPagoCommand.ExecuteAsync(null);
        Assert.Equal("Ingresa un monto válido que no supere el saldo.", pagina.Aviso);
        pagina.Monto = "139000";
        await pagina.GuardarPagoCommand.ExecuteAsync(null);
        Assert.Equal(("Pagada", "$ 0,00", 2), (pagina.Estado!.Texto, pagina.Saldo, pagina.Pagos.Count));

        await pagina.AnularCommand.ExecuteAsync(null);
        Assert.Equal("Escribe el motivo de la anulación.", pagina.Aviso);
        pagina.Motivo = "Error en el cliente";
        await pagina.AnularCommand.ExecuteAsync(null);
        Assert.True(pagina.Anulada);
        Assert.False(pagina.AnularCommand.CanExecute(null));
    }

    [Fact]
    public async Task Detalle_ElTecnicoNoAnula_YFacturaConQr()
    {
        var datos = new DemoVentasService();
        var detalle = new DetalleVentaViewModel(datos, Sesiones.Con(Rol.Tecnico), new PermissionService(), new NavegacionRegistrada());
        Assert.True(detalle.PuedeEditar);
        Assert.False(detalle.PuedeEliminar);

        var factura = new FacturaViewModel(datos);
        factura.Inicializar(PageKey.Factura, "v-124");
        await factura.CargarAsync();
        Assert.Equal(("Cafetería del centro de formación", "NIT 891.180.001-7"), (factura.Factura!.ClienteNombre, factura.Factura.ClienteIdentificacion));
        Assert.EndsWith("/factura-publica/AGS-000124", factura.Factura.UrlPublica);
    }
}
