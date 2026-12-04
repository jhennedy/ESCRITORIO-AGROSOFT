using Agrosoft.Core.Finance;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Finance.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Finance;

namespace Agrosoft.Desktop.Tests.Modules.Finance;

/// <summary>Finanzas, Registrar transacción y Metas de producción.</summary>
public class FinanzasViewModelTests
{
    private static DemoFinanzasService Datos() => new(DemoFinanzasService.TransaccionesPrototipo);

    [Fact]
    public async Task Indicadores_DelRangoPorDefecto()
    {
        var pagina = new FinanzasViewModel(Datos(), Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada());
        await pagina.CargarAsync();

        Assert.True(pagina.PuedeCrear);
        Assert.Equal(("$ 649.000", "$ 614.650", "$ 34.350", "8 de 11 transacciones"), (pagina.Ingresos, pagina.Egresos, pagina.Balance, pagina.Automaticas));
        Assert.Equal("Del 01/11/2026 al 09/11/2026 · 11 transacciones", pagina.Pie);
        Assert.False(pagina.HayFiltros);
        var primera = pagina.Filas[0];
        Assert.Equal(("09/11/2026 · 16:42", "+ $ 289.000", "Automática · venta"), (primera.FechaHora, primera.Monto, primera.Origen.Texto));
    }

    [Fact]
    public async Task Filtros_SeCombinanYSeLimpian()
    {
        var pagina = new FinanzasViewModel(Datos(), Sesiones.Con(Rol.Administrador), new PermissionService(), new NavegacionRegistrada());
        await pagina.CargarAsync();

        pagina.FiltroOrigen = "manual";
        Assert.Equal(3, pagina.Filas.Count);
        pagina.FiltroTipo = "egreso";
        Assert.Equal(["tx-008", "tx-009"], pagina.Filas.Select(f => f.Transaccion.Id));
        Assert.Equal("– $ 45.000", pagina.Filas[0].Monto);

        pagina.MenuFechasAbierto = true;
        pagina.BorradorHasta = new DateTime(2026, 11, 3);
        pagina.AplicarFechasCommand.Execute(null);
        Assert.Equal(["tx-009"], pagina.Filas.Select(f => f.Transaccion.Id));
        Assert.True(pagina.FiltroFechaActivo);
        Assert.True(pagina.HayFiltros);

        pagina.LimpiarFiltrosCommand.Execute(null);
        Assert.Equal(11, pagina.Filas.Count);
        Assert.False(pagina.HayFiltros);
    }

    [Fact]
    public async Task RegistrarTransaccion_ValidaYGuardaComoManual()
    {
        var datos = Datos();
        var navegacion = new NavegacionRegistrada();
        var pagina = new RegistrarTransaccionViewModel(datos, Sesiones.Con(Rol.Administrador), navegacion, new Notificador());

        await pagina.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Ingresa un monto válido.", pagina.ErrorMonto);
        Assert.Null(navegacion.Pagina);

        pagina.ElegirTipoCommand.Execute(TipoTransaccion.Ingreso);
        pagina.Categoria = "Otros ingresos";
        pagina.Monto = "45.000";
        pagina.Venta = "AGS-000128";
        await pagina.GuardarCommand.ExecuteAsync(null);

        var nueva = (await datos.ObtenerTransaccionesAsync())[0];
        Assert.Equal((TipoTransaccion.Ingreso, 45000m, "manual", "AGS-000128", "Otros ingresos", "Carlos Mendoza"),
            (nueva.Tipo, nueva.Monto, nueva.Origen, nueva.Relacionado, nueva.Descripcion, nueva.Usuario));
        Assert.Equal(new DateTime(2026, 11, 9, 17, 30, 0), nueva.FechaHora);
        Assert.Equal(PageKey.Finanzas, navegacion.Pagina);
    }

    [Fact]
    public async Task Metas_CalculaElAvanceYGuardaLaMeta()
    {
        var datos = Datos();
        var pagina = new MetasViewModel(datos, Sesiones.Con(Rol.Administrador), new NavegacionRegistrada(), new Notificador());
        await pagina.CargarAsync();

        Assert.Equal(("$ 14.500.000", "$ 12.618.000", "87,0 %", "$ 1.882.000"), (pagina.MetaAnual, pagina.Acumulado, pagina.Avance, pagina.Falta));
        Assert.True(pagina.VaBien);
        Assert.Equal(11, pagina.Filas.Count);
        Assert.Equal("Nov (al día 9)", pagina.Filas[^1].Mes);

        pagina.MetaAnio = "26";
        await pagina.GuardarMetaCommand.ExecuteAsync(null);
        Assert.Equal("El año debe tener 4 dígitos.", pagina.ErrorMeta);

        pagina.MetaUnidad = "Hortalizas";
        pagina.MetaAnio = "2026";
        pagina.MetaMonto = "10.000.000";
        await pagina.GuardarMetaCommand.ExecuteAsync(null);
        Assert.Equal(("Hortalizas", "$ 10.000.000", "Unidad Hortalizas"), (pagina.Unidad, pagina.MetaAnual, pagina.NotaUnidad));
    }

    [Fact]
    public void Metas_SoloElAdministradorDefineLaMeta()
    {
        var pagina = new MetasViewModel(Datos(), Sesiones.Con(Rol.Tecnico), new NavegacionRegistrada(), new Notificador());

        Assert.False(pagina.PuedeDefinir);
    }
}
