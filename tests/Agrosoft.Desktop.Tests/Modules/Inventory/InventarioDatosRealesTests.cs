using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;

namespace Agrosoft.Desktop.Tests.Modules.Inventory;

/// <summary>
/// Inventario con datos reales (modo API): catálogos del servidor en formularios y filtros, movimientos que se envían
/// al backend sin egresos de demostración, y detalles sin filas de ejemplo del prototipo.
/// </summary>
public class InventarioDatosRealesTests
{
    private static readonly OrigenDatos Real = new(true,
        [typeof(IInventarioService), typeof(IReservasInventarioService), typeof(IMovimientosInventarioService)],
        [typeof(IInventarioService), typeof(IReservasInventarioService), typeof(IMovimientosInventarioService)]);

    /// <summary>Catálogos como los devolvería el servidor (distintos de los del prototipo).</summary>
    private static async Task<DemoReservasInventarioService> CatalogosServidorAsync()
    {
        var servicio = new DemoReservasInventarioService();
        await servicio.GuardarCatalogoAsync(TipoCatalogo.Categoria,
            [new("Abonos", "Insumo", string.Empty, "1"), new("Corte", "Herramienta", string.Empty, "2")]);
        await servicio.GuardarCatalogoAsync(TipoCatalogo.Proveedor, [new("Proveedor SENA", string.Empty, string.Empty, "5")]);
        await servicio.GuardarCatalogoAsync(TipoCatalogo.Almacen,
            [new("Bodega SENA", "Sede", string.Empty, "7"), new("Bodega 2", "Patio", string.Empty, "8")]);
        return servicio;
    }

    private sealed class MovimientosRegistrados : IMovimientosInventarioService
    {
        public List<MovimientoInventario> Registrados { get; } = [];

        public IReadOnlyList<RegistroMovimiento> Kardex { get; init; } = [];

        public Task<IReadOnlyList<RegistroMovimiento>> ObtenerMovimientosAsync(string itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RegistroMovimiento>>(Kardex.Where(k => k.ItemId == itemId).ToList());

        public Task RegistrarAsync(MovimientoInventario movimiento, CancellationToken cancellationToken = default)
        {
            Registrados.Add(movimiento);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Movimiento_ConDatosReales_LoEnviaAlServidorSinEgresoDeDemostracion()
    {
        var finanzas = new DemoFinanzasService();
        var antes = (await finanzas.ObtenerTransaccionesAsync()).Count;
        var movimientos = new MovimientosRegistrados();
        var inventario = new DemoInventarioService();
        var pagina = new InventarioViewModel(inventario, Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada(),
            new Notificador(), new DialogService(), await CatalogosServidorAsync(), finanzas, movimientos, Real);
        pagina.Inicializar(PageKey.Inventario, new AbrirInventario(PestanaInventario.Movimientos, "in-1"));
        await pagina.CargarAsync();

        var m = pagina.Movimiento!;
        Assert.Equal(["Bodega SENA", "Bodega 2"], m.Almacenes);
        Assert.Equal(["Sin actividad"], m.Actividades);
        m.ElegirTipoCommand.Execute(TipoMovimiento.Traslado);
        Assert.False(m.MostrarUnidadDestino);
        m.AlmacenDestino = "Bodega 2";
        m.Presentaciones = 2;
        await m.GuardarCommand.ExecuteAsync(null);

        var enviado = Assert.Single(movimientos.Registrados);
        Assert.Equal("in-1", enviado.ItemId);
        Assert.Equal(TipoMovimientoInventario.Traslado, enviado.Tipo);
        Assert.Equal(2, enviado.Presentaciones);
        Assert.Equal("Bodega 2", enviado.AlmacenDestino);
        Assert.Null(enviado.CostoUnitarioPresentacion);
        Assert.Equal(antes, (await finanzas.ObtenerTransaccionesAsync()).Count);
        Assert.Equal("in-1", pagina.Movimiento!.ItemId);
    }

    [Fact]
    public async Task Movimiento_EnModoSimulado_ConservaElEgresoDelPrototipo()
    {
        var finanzas = new DemoFinanzasService();
        var antes = (await finanzas.ObtenerTransaccionesAsync()).Count;
        var pagina = new InventarioViewModel(new DemoInventarioService(), Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada(),
            new Notificador(), new DialogService(), new DemoReservasInventarioService(), finanzas, new DemoMovimientosInventarioService());
        pagina.Inicializar(PageKey.Inventario, new AbrirInventario(PestanaInventario.Movimientos, "in-1"));
        await pagina.CargarAsync();

        await pagina.Movimiento!.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(antes + 1, (await finanzas.ObtenerTransaccionesAsync()).Count);
        Assert.Equal(["Bodega principal", "Cuarto frío", "Taller"], pagina.Movimiento.Almacenes);
    }

    [Fact]
    public async Task Filtros_ConDatosReales_SalenDeLosCatalogosDelServidor()
    {
        var pagina = new InventarioViewModel(new DemoInventarioService(), Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada(),
            new Notificador(), new DialogService(), await CatalogosServidorAsync(), new DemoFinanzasService(), new MovimientosRegistrados(), Real);
        pagina.Inicializar(PageKey.Inventario, null);
        await pagina.CargarAsync();

        Assert.Contains(pagina.OpcionesAlmacen, o => o.Texto == "Bodega SENA");
        Assert.DoesNotContain(pagina.OpcionesAlmacen, o => o.Texto == "Cuarto frío");
        Assert.Contains(pagina.OpcionesProveedor, o => o.Texto == "Proveedor SENA");
        Assert.Contains(pagina.OpcionesCategoria, o => o.Texto == "Corte");
    }

    [Fact]
    public async Task Catalogo_EditarConservaElIdDelServidor()
    {
        var servicio = await CatalogosServidorAsync();
        var catalogo = new CatalogoViewModel(TipoCatalogo.Almacen, "Almacenes", string.Empty,
            await servicio.ObtenerCatalogoAsync(TipoCatalogo.Almacen), true, true, servicio);

        catalogo.EditarCommand.Execute(catalogo.Filas[0]);
        catalogo.Ubicacion = "Sede norte";
        await catalogo.GuardarCommand.ExecuteAsync(null);

        var guardado = (await servicio.ObtenerCatalogoAsync(TipoCatalogo.Almacen))[0];
        Assert.Equal("7", guardado.Id);
        Assert.Equal("Sede norte", guardado.Detalle);
    }

    private sealed class CatalogoQueFalla(IReservasInventarioService interno) : IReservasInventarioService
    {
        public Task<IReadOnlyList<ReservaInsumo>> ObtenerReservasInsumosAsync(CancellationToken cancellationToken = default) => interno.ObtenerReservasInsumosAsync(cancellationToken);

        public Task<IReadOnlyList<ReservaHerramienta>> ObtenerReservasHerramientasAsync(CancellationToken cancellationToken = default) => interno.ObtenerReservasHerramientasAsync(cancellationToken);

        public Task ReservarAsync(IEnumerable<ReservaInsumo> insumos, IEnumerable<ReservaHerramienta> herramientas, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LiberarActividadAsync(string actividadId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CambiarEstadoActividadAsync(string actividadId, string estado, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<EntradaCatalogo>> ObtenerCatalogoAsync(TipoCatalogo tipo, CancellationToken cancellationToken = default) => interno.ObtenerCatalogoAsync(tipo, cancellationToken);

        public Task<IReadOnlyList<EntradaCatalogo>> GuardarCatalogoAsync(TipoCatalogo tipo, IReadOnlyList<EntradaCatalogo> entradas, CancellationToken cancellationToken = default) =>
            throw new ServicioDatosException(ErroresDatos.Invalido("El almacén tiene insumos asociados."));
    }

    [Fact]
    public async Task Catalogo_SiElServidorRechazaElCambio_RestauraLaLista()
    {
        var servicio = new CatalogoQueFalla(await CatalogosServidorAsync());
        var catalogo = new CatalogoViewModel(TipoCatalogo.Almacen, "Almacenes", string.Empty,
            await servicio.ObtenerCatalogoAsync(TipoCatalogo.Almacen), true, true, servicio);

        await Assert.ThrowsAsync<ServicioDatosException>(() => catalogo.EliminarCommand.ExecuteAsync(catalogo.Filas[0]));

        Assert.Equal(2, catalogo.Filas.Count);
        Assert.Equal("Bodega SENA", catalogo.Filas[0].Nombre);
    }

    [Fact]
    public async Task Formulario_ConDatosReales_UsaCatalogosDelServidorYNoRegistraEgreso()
    {
        var finanzas = new DemoFinanzasService();
        var antes = (await finanzas.ObtenerTransaccionesAsync()).Count;
        var inventario = new DemoInventarioService();
        var form = new ItemFormularioViewModel(inventario, finanzas, Sesiones.Con(Rol.Administrador), new PermissionService(),
            new NavegacionRegistrada(), new Notificador(), await CatalogosServidorAsync(), Real);
        form.Inicializar(PageKey.RegistrarInsumo, null);
        await form.CargarAsync();

        Assert.Equal(["Abonos"], form.Categorias);
        Assert.Equal("Abonos", form.Categoria);
        Assert.Equal("Bodega SENA", form.Almacen);
        Assert.Equal("Proveedor SENA", form.Proveedor);
        Assert.DoesNotContain(form.Proveedores, p => p.Value == "Sin asignar");

        form.Tipo = TipoItem.Herramienta;
        Assert.Equal(["Corte"], form.Categorias);
        Assert.Equal("Corte", form.Categoria);
        Assert.Equal("Bodega SENA", form.Almacen);

        form.Tipo = TipoItem.Insumo;
        await form.GuardarCommand.ExecuteAsync(null);

        Assert.Contains(await inventario.ObtenerItemsAsync(), i => i.Categoria == "Abonos" && i.Almacen == "Bodega SENA");
        Assert.Equal(antes, (await finanzas.ObtenerTransaccionesAsync()).Count);
    }

    [Fact]
    public void Formulario_TextosSegunElOrigenDeLosDatos()
    {
        var real = new ItemFormularioViewModel(new DemoInventarioService(), new DemoFinanzasService(), Sesiones.Con(Rol.Administrador),
            new PermissionService(), new NavegacionRegistrada(), new Notificador(), new DemoReservasInventarioService(), Real);
        var simulado = new ItemFormularioViewModel(new DemoInventarioService(), new DemoFinanzasService(), Sesiones.Con(Rol.Administrador),
            new PermissionService(), new NavegacionRegistrada(), new Notificador());

        // La API exige el proveedor y no se registra el egreso en Finanzas (aún simulado).
        Assert.True(real.ProveedorObligatorio);
        Assert.Equal("Proveedor", real.EtiquetaProveedor);
        Assert.DoesNotContain("Finanzas", real.NotaAlGuardar);

        Assert.False(simulado.ProveedorObligatorio);
        Assert.Equal("Proveedor (opcional)", simulado.EtiquetaProveedor);
        Assert.Contains("Finanzas", simulado.NotaAlGuardar);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task CatalogoAlmacen_SinUbicacion_SoloSeGuardaSiNoEsObligatoria(bool obligatoria, bool puedeGuardar)
    {
        var servicio = await CatalogosServidorAsync();
        var catalogo = new CatalogoViewModel(TipoCatalogo.Almacen, "Almacenes", string.Empty,
            await servicio.ObtenerCatalogoAsync(TipoCatalogo.Almacen), true, true, servicio, ubicacionObligatoria: obligatoria);

        catalogo.Nombre = "Bodega nueva";

        Assert.Equal(obligatoria, catalogo.UbicacionObligatoria);
        Assert.Equal(puedeGuardar, catalogo.GuardarCommand.CanExecute(null));

        catalogo.Ubicacion = "Sede norte";
        Assert.True(catalogo.GuardarCommand.CanExecute(null));
    }

    [Fact]
    public async Task DetalleInsumo_ConDatosReales_MuestraKardexYReservasDelServidor()
    {
        var kardex = new MovimientosRegistrados
        {
            Kardex =
            [
                new("9", "in-1", new DateTime(2026, 12, 1), TipoMovimientoInventario.Entrada, 3, 3000, 90000, "Compra", string.Empty, "Bodega principal"),
                new("10", "in-2", new DateTime(2026, 12, 1), TipoMovimientoInventario.Salida, 1, 1000, 0, string.Empty, "Bodega principal", string.Empty),
            ],
        };
        var reservas = new DemoReservasInventarioService();
        var detalle = new DetalleInsumoViewModel(new DemoInventarioService(), Sesiones.Con(Rol.Tecnico), new PermissionService(),
            new NavegacionRegistrada(), kardex, reservas, Real);
        detalle.Inicializar(PageKey.DetalleInsumo, "in-1");
        await detalle.CargarAsync();

        var fila = Assert.Single(detalle.Kardex);
        Assert.Equal("01/12/2026", fila[0]);
        Assert.Equal("Entrada", fila[1]);
        Assert.StartsWith("+ 3 ", fila[2], StringComparison.Ordinal);
        Assert.EndsWith("· Compra", fila[2], StringComparison.Ordinal);
        Assert.Equal("Bodega principal", fila[3]);
        Assert.DoesNotContain(detalle.Kardex, k => k[0] == "08/11/2026");

        // Las reservas de ejemplo no tienen ItemId: con datos reales no se atribuyen a este insumo.
        Assert.Empty(detalle.Reservas);
    }

    [Fact]
    public async Task DetalleHerramienta_ConDatosReales_SinUsosDeEjemploYGuardaElMantenimiento()
    {
        var inventario = new DemoInventarioService();
        var detalle = new DetalleHerramientaViewModel(inventario, Sesiones.Con(Rol.Administrador), new PermissionService(),
            new NavegacionRegistrada(), new Notificador(), Real);
        detalle.Inicializar(PageKey.DetalleHerramienta, "he-1");
        await detalle.CargarAsync();

        Assert.Empty(detalle.Usos);
        Assert.Null(detalle.FechaMantenimiento);

        detalle.FechaMantenimiento = new DateTime(2026, 12, 15);
        await detalle.GuardarMantenimientoCommand.ExecuteAsync(null);

        Assert.Equal(new DateOnly(2026, 12, 15), (await inventario.ObtenerItemAsync("he-1"))!.FechaMantenimiento);
    }
}
