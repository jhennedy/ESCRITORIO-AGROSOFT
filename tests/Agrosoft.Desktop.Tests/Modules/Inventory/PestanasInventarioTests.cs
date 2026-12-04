using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;

namespace Agrosoft.Desktop.Tests.Modules.Inventory;

/// <summary>Inventario: pestañas Movimientos, Reservas y Catálogos.</summary>
public class PestanasInventarioTests
{
    private static async Task<(InventarioViewModel Pagina, DemoFinanzasService Finanzas, NavegacionRegistrada Navegacion)> CrearAsync(Rol rol, object? parametro = null)
    {
        var finanzas = new DemoFinanzasService();
        var navegacion = new NavegacionRegistrada();
        var pagina = new InventarioViewModel(new DemoInventarioService(), Sesiones.Con(rol), new PermissionService(), navegacion,
            new Notificador(), new DialogService(), new DemoReservasInventarioService(), finanzas);
        pagina.Inicializar(PageKey.Inventario, parametro);
        await pagina.CargarAsync();
        return (pagina, finanzas, navegacion);
    }

    [Fact]
    public async Task Movimiento_CalculaCostosYMuestraCamposSegunTipo()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Administrador);
        var m = pagina.Movimiento!;

        Assert.Equal("in-1", m.ItemId);
        Assert.Equal("1.000 g", m.CantidadUso);
        Assert.Equal("$ 50,00", m.CostoUnitarioUso);
        Assert.Equal("$ 50.000,00", m.CostoTotal);
        // 18 bolsas × 42.500 + 50.000
        Assert.Equal("$ 815.000,00", m.ValorResultante);
        Assert.Equal((false, true, false), (m.MostrarOrigen, m.MostrarDestino, m.MostrarUnidadDestino));

        m.ElegirTipoCommand.Execute(TipoMovimiento.Traslado);
        Assert.Equal((true, true, true), (m.MostrarOrigen, m.MostrarDestino, m.MostrarUnidadDestino));
        Assert.Equal("$ 715.000,00", m.ValorResultante);
    }

    [Fact]
    public async Task Entrada_RegistraEgresoEnFinanzas()
    {
        var (pagina, finanzas, _) = await CrearAsync(Rol.Administrador);
        var m = pagina.Movimiento!;
        m.Presentaciones = 2;

        await m.GuardarCommand.ExecuteAsync(null);

        var tx = Assert.Single(await finanzas.ObtenerTransaccionesAsync());
        Assert.Equal((TipoTransaccion.Egreso, "Compra de insumos", 100000m, "compra"), (tx.Tipo, tx.Categoria, tx.Monto, tx.Origen));
        Assert.Equal("Fungicida cúprico · 2 bolsas", tx.Descripcion);
    }

    [Fact]
    public async Task RegistrarEntradaDesdeAviso_AbreMovimientosConElItem()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Tecnico);

        pagina.RegistrarMovimientoCommand.Execute("in-5");

        Assert.Equal(PestanaInventario.Movimientos, pagina.Pestana);
        Assert.Equal("in-5", pagina.Movimiento!.ItemId);
        Assert.Equal(TipoMovimiento.Entrada, pagina.Movimiento.Tipo);
    }

    [Fact]
    public async Task Reservas_IndicadoresYFiltros()
    {
        var (pagina, _, navegacion) = await CrearAsync(Rol.Administrador);
        var r = pagina.Reservas!;

        Assert.True(r.MostrarIndicadores);
        Assert.Equal(("4", "$ 89.650,00", "4 tipos · 8 und", "1 actividad"), (r.InsumosReservados, r.ValorReservado, r.HerramientasOcupadas, r.EnUso));
        Assert.Equal(4, r.Insumos.Count);

        r.FiltrosInsumos.Estado = "En uso";
        Assert.Equal(["Herbicida orgánico", "Guantes de nitrilo"], r.Insumos.Select(f => f.Nombre));
        Assert.Equal("ESTADO: EN USO", r.FiltrosInsumos.EtiquetaEstado);

        r.FiltrosInsumos.Busqueda = "cogollero";
        Assert.True(r.SinInsumos);
        r.FiltrosInsumos.LimpiarCommand.Execute(null);
        Assert.Single(r.Insumos);

        r.FiltrosHerramientas.Fecha = "today";
        Assert.Empty(r.Herramientas);
        r.FiltrosHerramientas.Fecha = "next7";
        Assert.Equal(["Bomba de espalda 20 L", "Pala punta redonda", "Tijeras de podar"], r.Herramientas.Select(f => f.Nombre));
        Assert.Equal(("1 de 2 ocupadas · ", "1 libre"), (r.Herramientas[0].Ocupadas, r.Herramientas[0].Libres));

        r.VerActividadCommand.Execute(null);
        Assert.Equal(PageKey.Actividades, navegacion.Pagina);
    }

    [Fact]
    public async Task Reservas_AprendizNoVeIndicadores()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Aprendiz);

        Assert.False(pagina.Reservas!.MostrarIndicadores);
    }

    [Theory]
    [InlineData(Rol.Administrador, true, true)]
    [InlineData(Rol.Tecnico, true, false)]
    [InlineData(Rol.Aprendiz, false, false)]
    public async Task Catalogos_PermisosSegunRol(Rol rol, bool editar, bool eliminar)
    {
        var (pagina, _, _) = await CrearAsync(rol);

        Assert.Equal(["Categorías", "Proveedores", "Almacenes"], pagina.Catalogos.Select(c => c.Titulo));
        Assert.All(pagina.Catalogos, c => Assert.Equal((editar, eliminar), (c.PuedeEditar, c.PuedeEliminar)));
    }

    [Fact]
    public async Task Catalogo_AgregaEditaYElimina()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Administrador);
        var almacenes = pagina.Catalogos[2];

        Assert.False(almacenes.GuardarCommand.CanExecute(null));
        almacenes.Nombre = "Vivero";
        almacenes.Ubicacion = "Zona norte";
        await almacenes.GuardarCommand.ExecuteAsync(null);
        Assert.Equal(("Vivero", "Zona norte"), (almacenes.Filas[3].Nombre, almacenes.Filas[3].Detalle));
        Assert.Equal(string.Empty, almacenes.Nombre);

        almacenes.EditarCommand.Execute(almacenes.Filas[0]);
        Assert.Equal(("Editar", "Guardar cambios", "Bodega principal"), (almacenes.TituloFormulario, almacenes.TextoBoton, almacenes.Nombre));
        almacenes.Nombre = "Bodega central";
        await almacenes.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Bodega central", almacenes.Filas[0].Nombre);

        await almacenes.EliminarCommand.ExecuteAsync(almacenes.Filas[1]);
        Assert.Equal(["Bodega central", "Taller", "Vivero"], almacenes.Filas.Select(f => f.Nombre));
        Assert.Equal("Herramienta", pagina.Catalogos[0].Filas[2].Tipo.Texto);
    }
}
