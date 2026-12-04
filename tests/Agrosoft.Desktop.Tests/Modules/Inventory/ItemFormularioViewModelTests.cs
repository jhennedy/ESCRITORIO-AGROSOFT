using System.ComponentModel;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;

namespace Agrosoft.Desktop.Tests.Modules.Inventory;

/// <summary>"Registrar insumo o herramienta" y detalles de insumo y herramienta (Inventario.tsx).</summary>
public class ItemFormularioViewModelTests
{
    private sealed record Contexto(ItemFormularioViewModel Form, NavegacionFalsa Navegacion, DemoInventarioService Inventario, DemoFinanzasService Finanzas);

    private static async Task<Contexto> CrearAsync(string? editarId = null)
    {
        var inventario = new DemoInventarioService();
        var finanzas = new DemoFinanzasService();
        var navegacion = new NavegacionFalsa();
        var form = new ItemFormularioViewModel(inventario, finanzas, Sesiones.Con(Rol.Administrador), new PermissionService(), navegacion, new Notificador());
        form.Inicializar(PageKey.RegistrarInsumo, editarId);
        await form.CargarAsync();
        return new(form, navegacion, inventario, finanzas);
    }

    [Fact]
    public async Task Insumo_EmpiezaConElEjemploYCalculaLaConversion()
    {
        var c = await CrearAsync();
        var f = c.Form;

        Assert.Equal(("Abono orgánico compostado", "Fertilizante", "Bulto", "50", "kg", "g"), (f.Nombre, f.Categoria, f.Presentacion, f.CantidadPresentacion, f.UnidadPresentacion, f.UnidadUso));
        Assert.Equal("50.000 g", f.FactorConversion);
        Assert.Equal("1 bulto = 50 kg = 50.000 g", f.TextoConversion);
        Assert.Equal("300.000 g", f.StockUso);
        Assert.Equal("$ 0,84 / g", f.PrecioUso);
        Assert.Equal("$ 252.000,00", f.ValorInventario);
        Assert.False(f.TieneErrores);
        Assert.False(f.AlertaMinimo);
    }

    [Fact]
    public async Task Insumo_UnidadesIncompatibles_YPrecioVacio_SonErrores()
    {
        var f = (await CrearAsync()).Form;

        f.UnidadUso = "ml";
        Assert.Equal("La unidad de uso no es compatible con la unidad de la presentación.", f.ErrorCompatibilidad);
        Assert.Equal("—", f.FactorConversion);
        Assert.True(f.TieneErrores);
        Assert.False(f.GuardarCommand.CanExecute(null));

        f.UnidadUso = "kg";
        f.PrecioPresentacion = string.Empty;
        Assert.Null(f.ErrorCompatibilidad);
        Assert.Equal("Ingresa el costo de la compra.", f.ErrorPrecioPresentacion);
    }

    [Fact]
    public async Task Insumo_StockEnElMinimo_MuestraLaAlerta()
    {
        var f = (await CrearAsync()).Form;

        f.StockPresentaciones = "1";

        Assert.True(f.AlertaMinimo);
    }

    [Fact]
    public async Task Herramienta_CargaElEjemplo_YLaCategoriaMotorizadaCargaLaGuadana()
    {
        var f = (await CrearAsync()).Form;

        f.Tipo = TipoItem.Herramienta;
        Assert.Equal(("Pala punta redonda", "Herramienta manual", "Taller", "10", "350000"), (f.Nombre, f.Categoria, f.Almacen, f.Cantidad, f.Costo));
        Assert.Equal("$ 35.000,00", f.CostoPorUnidad);
        Assert.Equal("$ 350.000,00", f.TotalLote);

        f.Categoria = "Herramienta motorizada";
        Assert.Equal(("Guadaña a gasolina", "1", "2500000", ModoCosto.PorUnidad, true), (f.Nombre, f.Cantidad, f.Costo, f.ModoCosto, f.Depreciar));
        Assert.Equal("$ 5.000,00 / hora", f.DepreciacionPorHora);
    }

    [Fact]
    public async Task Herramienta_CambiarLaFormaDelCosto_ConvierteElValor()
    {
        var f = (await CrearAsync()).Form;
        f.Tipo = TipoItem.Herramienta;

        f.ModoCosto = ModoCosto.PorUnidad;

        Assert.Equal("35000", f.Costo);
        Assert.Equal("$ 350.000,00", f.TotalLote);
    }

    [Fact]
    public async Task Herramienta_ValidaCantidadResidualYVidaUtil()
    {
        var f = (await CrearAsync()).Form;
        f.Tipo = TipoItem.Herramienta;

        f.Cantidad = "1,5";
        Assert.Equal("Ingresa cuántas unidades ingresan (número entero, mínimo 1).", f.ErrorCantidad);
        f.AjustarCantidadCommand.Execute("1");
        Assert.Equal("2", f.Cantidad);
        Assert.Null(f.ErrorCantidad);

        f.Depreciar = true;
        Assert.Equal("Ingresa la vida útil en horas.", f.ErrorVidaUtil);
        f.VidaUtilHoras = "100";
        f.ValorResidual = "999999";
        Assert.Equal("El valor residual no puede ser mayor que el costo por unidad.", f.ErrorValorResidual);
    }

    [Fact]
    public async Task GuardarNuevo_AgregaAlInventario_YRegistraElEgresoEnFinanzas()
    {
        var c = await CrearAsync();
        c.Form.Nombre = "Cal dolomita";

        await c.Form.GuardarCommand.ExecuteAsync(null);

        var item = (await c.Inventario.ObtenerItemsAsync()).Single(i => i.Nombre == "Cal dolomita");
        Assert.Equal((300000d, 50000d, 6d), (item.StockUso, item.FactorConversion, item.StockPresentaciones));
        var egreso = Assert.Single(await c.Finanzas.ObtenerTransaccionesAsync());
        Assert.Equal((TipoTransaccion.Egreso, "Compra de insumos", 252000m, "compra", "Administrador"),
            (egreso.Tipo, egreso.Categoria, egreso.Monto, egreso.Origen, egreso.Usuario));
        Assert.Equal("Cal dolomita · 6 bultos", egreso.Descripcion);
        Assert.Equal(PageKey.Inventario, c.Navegacion.Pagina);
    }

    [Fact]
    public async Task Editar_CargaElItem_ConservaReservado_YNoRegistraEgreso()
    {
        var c = await CrearAsync("in-3");
        Assert.Equal(("Herbicida orgánico", "Garrafa", "20", "L", "ml"), (c.Form.Nombre, c.Form.Presentacion, c.Form.CantidadPresentacion, c.Form.UnidadPresentacion, c.Form.UnidadUso));

        c.Form.StockPresentaciones = "10";
        await c.Form.GuardarCommand.ExecuteAsync(null);

        var item = await c.Inventario.ObtenerItemAsync("in-3");
        Assert.Equal((200000d, 20000d), (item!.StockUso, item.Reservado));
        Assert.Empty(await c.Finanzas.ObtenerTransaccionesAsync());
    }

    [Fact]
    public async Task EditarHerramienta_CargaDepreciacion()
    {
        var f = (await CrearAsync("he-1")).Form;

        Assert.Equal((TipoItem.Herramienta, "1", true, "440", "220000"), (f.Tipo, f.Cantidad, f.Depreciar, f.VidaUtilHoras, f.ValorResidual));
        Assert.Equal("Herramienta motorizada", f.Categoria);
    }

    [Fact]
    public async Task DetalleInsumo_CalculaIndicadoresYBarra()
    {
        var inventario = new DemoInventarioService();
        var navegacion = new NavegacionFalsa();
        var detalle = new DetalleInsumoViewModel(inventario, Sesiones.Con(Rol.Tecnico), new PermissionService(), navegacion);
        detalle.Inicializar(PageKey.DetalleInsumo, "in-1");
        await detalle.CargarAsync();

        Assert.Equal(("18 bolsas · 18.000 g", "15.500 g", "$ 42,50", "$ 765.000,00"), (detalle.Stock, detalle.Disponible, detalle.PrecioUso, detalle.Valor));
        Assert.Equal(15500d / 18000d, detalle.ProporcionDisponible, 6);
        Assert.Equal("1 bolsa = 1.000 g", detalle.Datos.Single(d => d.Key == "Factor").Value);

        detalle.RegistrarMovimientoCommand.Execute(null);
        Assert.Equal(new AbrirInventario(PestanaInventario.Movimientos, "in-1"), navegacion.Parametro);
    }

    [Fact]
    public async Task DetalleHerramienta_CalculaDepreciacion_YDarDeBajaGuardaSoloConPermiso()
    {
        var inventario = new DemoInventarioService();
        var detalle = new DetalleHerramientaViewModel(inventario, Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionFalsa(), new Notificador());
        detalle.Inicializar(PageKey.DetalleHerramienta, "he-1");
        await detalle.CargarAsync();

        Assert.Equal("143 de 440 · 32,5 %", detalle.TextoHoras);
        Assert.Equal("$ 4.454,55", detalle.Calculos.Single(c => c.Key == "Depreciación por hora").Value);
        Assert.Equal("$ 1.543.000,00", detalle.Calculos.Single(c => c.Key == "Valor en libros").Value);

        await detalle.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Equal(EstadoItem.DeBaja, (await inventario.ObtenerItemAsync("he-1"))!.Estado);
        Assert.Equal("De baja", detalle.Estado.Texto);
        Assert.False(detalle.DarDeBajaCommand.CanExecute(null));

        var aprendiz = new DetalleHerramientaViewModel(inventario, Sesiones.Con(Rol.Aprendiz), new PermissionService(), new NavegacionFalsa(), new Notificador());
        aprendiz.Inicializar(PageKey.DetalleHerramienta, "he-2");
        await aprendiz.CargarAsync();
        await aprendiz.DarDeBajaCommand.ExecuteAsync(null);
        Assert.Equal("Dada de baja", aprendiz.TextoBaja);
        Assert.Equal(EstadoItem.Mantenimiento, (await inventario.ObtenerItemAsync("he-2"))!.Estado);
    }

    [Fact]
    public async Task DetalleInsumo_ConUnaHerramienta_MuestraElPrimerInsumo()
    {
        var detalle = new DetalleInsumoViewModel(new DemoInventarioService(), Sesiones.Con(Rol.Aprendiz), new PermissionService(), new NavegacionFalsa());
        detalle.Inicializar(PageKey.DetalleInsumo, "he-1");
        await detalle.CargarAsync();

        Assert.Equal("in-1", detalle.Item?.Id);
        Assert.False(detalle.PuedeEditar);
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
