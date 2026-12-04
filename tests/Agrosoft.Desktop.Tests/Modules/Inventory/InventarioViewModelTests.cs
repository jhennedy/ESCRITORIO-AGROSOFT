using System.ComponentModel;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Inventory;

namespace Agrosoft.Desktop.Tests.Modules.Inventory;

/// <summary>Inventario: pestaña "Insumos y herramientas" (ItemsList de Inventario.tsx).</summary>
public class InventarioViewModelTests
{
    private sealed record Contexto(InventarioViewModel Pagina, NavegacionFalsa Navegacion, DialogService Dialogos, DemoInventarioService Datos);

    private static async Task<Contexto> CrearAsync(Rol rol, object? parametro = null)
    {
        var datos = new DemoInventarioService();
        var navegacion = new NavegacionFalsa();
        var dialogos = new DialogService();
        var pagina = new InventarioViewModel(datos, Sesiones.Con(rol), new PermissionService(), navegacion, new Notificador(), dialogos,
            new DemoReservasInventarioService(), new Agrosoft.Infrastructure.Finance.DemoFinanzasService());
        pagina.Inicializar(PageKey.Inventario, parametro);
        await pagina.CargarAsync();
        return new(pagina, navegacion, dialogos, datos);
    }

    [Fact]
    public async Task Indicadores_YAvisos_SalenDeLosDatos()
    {
        var c = await CrearAsync(Rol.Administrador);

        Assert.Equal("$ 5.822.000,00", c.Pagina.ValorInventario);
        Assert.Equal("2", c.Pagina.InsumosBajoMinimo);
        Assert.Equal("179.500 unidades de uso", c.Pagina.StockReservado);
        Assert.Equal("3", c.Pagina.HerramientasYActivos);
        Assert.Equal(
            ["Semilla de frijol cargamento bajo el mínimo", "Insecticida biológico sin disponible"],
            c.Pagina.Avisos.Select(a => a.Texto));
    }

    [Theory]
    [InlineData(Rol.Administrador, true, true, true, true, true)]
    [InlineData(Rol.Tecnico, true, true, false, false, true)]
    [InlineData(Rol.Aprendiz, false, false, false, false, false)]
    public async Task Permisos_YValorSegunRol(Rol rol, bool crear, bool editar, bool eliminar, bool valor, bool avisos)
    {
        var c = await CrearAsync(rol);

        Assert.Equal((crear, editar, eliminar, valor), (c.Pagina.PuedeCrear, c.Pagina.PuedeEditar, c.Pagina.PuedeEliminar, c.Pagina.MostrarValor));
        Assert.Equal(avisos, c.Pagina.Avisos.Count > 0);
        Assert.Equal(crear, c.Pagina.MostrarAcciones);
    }

    [Fact]
    public async Task Filas_FormateanStockDisponibleYEstado()
    {
        var c = await CrearAsync(Rol.Administrador);

        var fungicida = c.Pagina.Filas[0];
        Assert.Equal(("18 bolsas", "18.000 g", "15.500 g", "Reservado 2.500 g", "5.000 g", "$ 765.000,00", "Activo"),
            (fungicida.Stock, fungicida.StockUso, fungicida.Disponible, fungicida.Reservado, fungicida.Minimo, fungicida.Valor, fungicida.Estado.Texto));
        var insecticida = c.Pagina.Filas.Single(f => f.Item.Id == "in-5");
        Assert.True(insecticida.DisponibleAgotado);
        Assert.Equal("Bajo mínimo", insecticida.Estado.Texto);
        var guadana = c.Pagina.Filas.Single(f => f.Item.Id == "he-1");
        Assert.Equal(("1 und", "—", "—", "Herramienta"), (guadana.Stock, guadana.Disponible, guadana.Minimo, guadana.Tipo.Texto));
    }

    [Fact]
    public async Task FiltrosYBusqueda_SeCombinan()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        c.Pagina.FiltroCategoria = "Agroquímico";
        Assert.Equal(["in-1", "in-3", "in-5"], c.Pagina.Filas.Select(f => f.Item.Id));
        Assert.Equal("CATEGORÍA: AGROQUÍMICO", c.Pagina.EtiquetaCategoria);

        c.Pagina.FiltroAlmacen = "Cuarto frío";
        Assert.Equal(["in-3", "in-5"], c.Pagina.Filas.Select(f => f.Item.Id));

        c.Pagina.Busqueda = "HERBICIDA";
        Assert.Equal(["in-3"], c.Pagina.Filas.Select(f => f.Item.Id));

        c.Pagina.FiltroEstado = "Inactivo";
        Assert.True(c.Pagina.SinResultados);
        Assert.Equal("Mostrando 0 de 0", c.Pagina.TextoPaginacion);

        c.Pagina.LimpiarFiltrosCommand.Execute(null);
        Assert.Equal(8, c.Pagina.Filas.Count);
        Assert.Equal("CATEGORÍA", c.Pagina.EtiquetaCategoria);
    }

    [Fact]
    public async Task Paginacion_DeOchoEnOcho()
    {
        var c = await CrearAsync(Rol.Administrador);
        var base1 = c.Pagina.Filas[0].Item;
        for (var i = 0; i < 3; i++)
        {
            await c.Datos.GuardarItemAsync(base1 with { Id = string.Empty, Nombre = $"Copia {i}" });
        }

        await c.Pagina.CargarAsync();

        Assert.Equal("Mostrando 8 de 11", c.Pagina.TextoPaginacion);
        Assert.False(c.Pagina.PaginaAnteriorCommand.CanExecute(null));
        c.Pagina.PaginaSiguienteCommand.Execute(null);
        Assert.Equal("Mostrando 3 de 11", c.Pagina.TextoPaginacion);
        Assert.False(c.Pagina.PaginaSiguienteCommand.CanExecute(null));
    }

    [Fact]
    public async Task RegistrarEntradaDeUnAviso_AbreMovimientosConEseItem()
    {
        var c = await CrearAsync(Rol.Tecnico);

        c.Pagina.RegistrarMovimientoCommand.Execute("in-4");

        Assert.Equal(PestanaInventario.Movimientos, c.Pagina.Pestana);
        Assert.Equal(("in-4", TipoMovimiento.Entrada), (c.Pagina.MovimientoItemId, c.Pagina.MovimientoTipo));
        Assert.False(c.Pagina.MostrarAcciones);
    }

    [Fact]
    public async Task AbrirEnReservas_CambiaElEncabezado()
    {
        var c = await CrearAsync(Rol.Aprendiz, new AbrirInventario(PestanaInventario.Reservas));

        Assert.Equal("Reservas y herramientas ocupadas", c.Pagina.TituloPagina);
    }

    [Fact]
    public async Task FilaYEditar_NavegaAlDetalleYAlFormulario()
    {
        var c = await CrearAsync(Rol.Administrador);

        c.Pagina.VerDetalleCommand.Execute(c.Pagina.Filas.Single(f => f.Item.Id == "he-2"));
        Assert.Equal((PageKey.DetalleHerramienta, (object?)"he-2"), (c.Navegacion.Pagina, c.Navegacion.Parametro));

        c.Pagina.EditarItemCommand.Execute(c.Pagina.Filas[0]);
        Assert.Equal((PageKey.RegistrarInsumo, (object?)"in-1"), (c.Navegacion.Pagina, c.Navegacion.Parametro));
    }

    [Fact]
    public async Task Eliminar_PideConfirmacion_YSoloElAdministrador()
    {
        var tecnico = await CrearAsync(Rol.Tecnico);
        await tecnico.Pagina.EliminarItemCommand.ExecuteAsync(tecnico.Pagina.Filas[0]);
        Assert.Null(tecnico.Dialogos.Actual);

        var c = await CrearAsync(Rol.Administrador);
        var eliminando = c.Pagina.EliminarItemCommand.ExecuteAsync(c.Pagina.Filas[0]);
        var confirmacion = Assert.IsType<ConfirmacionViewModel>(c.Dialogos.Actual);
        confirmacion.ConfirmarCommand.Execute(null);
        await eliminando;

        Assert.Equal(7, c.Pagina.Filas.Count);
        Assert.Null(await c.Datos.ObtenerItemAsync("in-1"));
    }

    [Fact]
    public void EstadoMostrado_SigueItemStatusDelPrototipo()
    {
        var item = new ItemInventario("x", "X", TipoItem.Insumo, "Semillas", "", "", "Sólido", EstadoItem.Disponible, "", "Bolsa", 1, "kg", "g", 1000, 1, 1000, 0, 500, 0);

        Assert.Equal("Activo", item.EstadoMostrado);
        Assert.Equal("Bajo mínimo", (item with { Reservado = 600 }).EstadoMostrado);
        Assert.Equal("Inactivo", (item with { Estado = EstadoItem.Inactivo, Reservado = 600 }).EstadoMostrado);
        Assert.Equal("De baja", (item with { Tipo = TipoItem.Herramienta, Estado = EstadoItem.DeBaja }).EstadoMostrado);
    }

    private sealed class NavegacionFalsa : INavigationService
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public event EventHandler? Navegado;

        public PageKey? Pagina { get; private set; }

        public object? Parametro { get; private set; }

        public PageKey? PaginaActual => Pagina;

        public PageViewModel? VistaActual => null;

        public bool PuedeVolver => false;

        public void NavegarA(PageKey pagina, object? parametro = null)
        {
            (Pagina, Parametro) = (pagina, parametro);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PaginaActual)));
            Navegado?.Invoke(this, EventArgs.Empty);
        }

        public void Volver()
        {
        }

        public void Reiniciar() => Pagina = null;
    }
}
