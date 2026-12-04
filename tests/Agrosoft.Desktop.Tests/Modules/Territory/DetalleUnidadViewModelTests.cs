using System.ComponentModel;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Territory;

/// <summary>Detalle de unidad (DetalleUnidad.tsx): pestañas Cultivos, Mapa y Rotación.</summary>
public class DetalleUnidadViewModelTests
{
    private sealed record Contexto(
        DetalleUnidadViewModel Pagina,
        NavegacionFalsa Navegacion,
        DialogService Dialogos,
        Notificador Avisos,
        ContextoCultivoService Cultivo,
        DemoTerritorioService Datos);

    private static async Task<Contexto> CrearAsync(Rol rol, object? parametro = null)
    {
        var datos = new DemoTerritorioService();
        var navegacion = new NavegacionFalsa();
        var dialogos = new DialogService();
        var avisos = new Notificador();
        var cultivo = new ContextoCultivoService(datos);
        var pagina = new DetalleUnidadViewModel(datos, Sesiones.Con(rol), new PermissionService(), navegacion, avisos, dialogos, cultivo);
        pagina.Inicializar(PageKey.DetalleUnidad, parametro ?? "1");
        await pagina.CargarAsync();
        return new(pagina, navegacion, dialogos, avisos, cultivo, datos);
    }

    [Fact]
    public async Task Cultivos_MuestraLasTarjetasConLosDatosDelPrototipo()
    {
        var c = await CrearAsync(Rol.Administrador);

        Assert.Equal(["Fríjol", "Maíz"], c.Pagina.Tarjetas.Select(t => t.Nombre));
        var frijol = c.Pagina.Tarjetas[0];
        Assert.Equal("Lote 1 · Sublote 1A", frijol.Ubicacion);
        Assert.Equal("02/09/2026", frijol.Siembra);
        Assert.Equal("Sin definir", frijol.Finalizacion);
        Assert.Equal("Laura Gómez", frijol.Encargado);
        Assert.Equal("$ 412.500,00", frijol.Costo);
        Assert.Equal("Activo", frijol.Estado.Texto);
    }

    [Theory]
    [InlineData(Rol.Administrador, true)]
    [InlineData(Rol.Tecnico, true)]
    [InlineData(Rol.Aprendiz, false)]
    public async Task LaTarjetaAgregarCultivo_SoloAparece_SiElRolPuedeCrear(Rol rol, bool aparece)
    {
        var c = await CrearAsync(rol);

        Assert.Equal(aparece, c.Pagina.ElementosCultivos.OfType<AgregarCultivoTarjeta>().Any());
        Assert.Equal(c.Pagina.Tarjetas.Count, c.Pagina.ElementosCultivos.OfType<TarjetaCultivo>().Count());
    }

    [Fact]
    public async Task Rotacion_OrdenaDeLaSiembraMasRecienteALaMasAntigua()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(["Maíz", "Fríjol"], c.Pagina.Rotacion.Select(f => f.Cultivo));
        Assert.All(c.Pagina.Rotacion, f => Assert.Equal("Lote 1", f.Lote));
    }

    [Fact]
    public async Task Mapa_RecibeLotesYHastaCuatroSublotes()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(["Lote 1", "Lote 2", "Lote 3"], c.Pagina.LotesMapa);
        Assert.InRange(c.Pagina.SublotesMapa.Count, 1, 4);
    }

    [Fact]
    public async Task AbrirConPestana_SeleccionaEsaPestana()
    {
        var c = await CrearAsync(Rol.Tecnico, new AbrirDetalleUnidad("1", PestanaDetalleUnidad.Cultivos));

        Assert.Equal(PestanaDetalleUnidad.Cultivos, c.Pagina.Pestana);
        Assert.Equal("Pancoger", c.Pagina.Unidad?.Nombre);
    }

    [Fact]
    public async Task Finalizar_AbreCosechasConLaCosechaPendiente()
    {
        var c = await CrearAsync(Rol.Tecnico);

        await c.Pagina.FinalizarCultivoCommand.ExecuteAsync(c.Pagina.Tarjetas[0]);

        Assert.Equal(PageKey.Cosechas, c.Navegacion.Pagina);
        var pendiente = Assert.IsType<CosechaPendiente>(c.Navegacion.Parametro);
        Assert.Equal(("crop-1", "Fríjol", "Pancoger", "Lote 1", "Sublote 1A"),
            (pendiente.CultivoId, pendiente.CultivoNombre, pendiente.UnidadNombre, pendiente.LoteNombre, pendiente.SubloteNombre));
        Assert.False(c.Cultivo.HayCultivoActivo);
    }

    [Fact]
    public async Task Finalizar_NoHaceNada_ParaElAprendiz()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        await c.Pagina.FinalizarCultivoCommand.ExecuteAsync(c.Pagina.Tarjetas[0]);

        Assert.Null(c.Navegacion.Pagina);
    }

    [Fact]
    public async Task Reabrir_DevuelveElCultivoFinalizadoAActivo()
    {
        var c = await CrearAsync(Rol.Administrador);
        var frijol = c.Pagina.Tarjetas[0].Origen;
        await c.Datos.GuardarCultivoAsync(frijol with { Estado = EstadoCultivo.Finalizado, FechaFinalizacion = new DateOnly(2026, 11, 1) });
        await c.Pagina.CargarAsync();
        Assert.True(c.Pagina.Tarjetas[0].EstaFinalizado);

        await c.Pagina.ReabrirCultivoCommand.ExecuteAsync(c.Pagina.Tarjetas[0]);

        Assert.False(c.Pagina.Tarjetas[0].EstaFinalizado);
        Assert.Equal("Sin definir", c.Pagina.Tarjetas[0].Finalizacion);
        Assert.Equal("Cultivo reabierto: ya puedes trabajar con él", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task TrabajarConEsteCultivo_LoActivaYAbreActividades()
    {
        var c = await CrearAsync(Rol.Aprendiz);
        c.Pagina.VerCultivoCommand.Execute(c.Pagina.Tarjetas[1]);
        var modal = Assert.IsType<DetalleCultivoViewModel>(c.Dialogos.Actual);
        Assert.True(modal.MostrarTrabajar);
        Assert.False(modal.MostrarReabrir);

        await modal.TrabajarCommand.ExecuteAsync(null);

        Assert.Null(c.Dialogos.Actual);
        Assert.Equal("Maíz", c.Cultivo.Actual?.CultivoNombre);
        Assert.Equal("Sublote 1B", c.Cultivo.Actual?.SubloteNombre);
        Assert.Equal(PageKey.Actividades, c.Navegacion.Pagina);
    }

    [Fact]
    public async Task EliminarCultivo_ConDependencias_MuestraElErrorDelPrototipo()
    {
        var c = await CrearAsync(Rol.Administrador);
        c.Pagina.EliminarCultivoCommand.Execute(c.Pagina.Tarjetas[0]);
        var modal = Assert.IsType<EliminarRegistroViewModel>(c.Dialogos.Actual);

        await modal.EliminarCommand.ExecuteAsync(null);

        Assert.StartsWith("El cultivo no se puede eliminar porque tiene", modal.Error, StringComparison.Ordinal);
        Assert.Equal(2, c.Pagina.Tarjetas.Count);
    }

    [Fact]
    public async Task EliminarCultivo_SinDependencias_LoQuitaYAvisa()
    {
        var c = await CrearAsync(Rol.Administrador);
        var nuevo = await c.Datos.GuardarCultivoAsync(new Cultivo(
            string.Empty, "1", "lot-2", null, "Cilantro", "Hortalizas", new DateOnly(2026, 10, 1), null,
            EstadoCultivo.Activo, null, string.Empty, 0m));
        await c.Pagina.CargarAsync();
        c.Pagina.EliminarCultivoCommand.Execute(c.Pagina.Tarjetas.Single(t => t.Id == nuevo.Id));

        await ((EliminarRegistroViewModel)c.Dialogos.Actual!).EliminarCommand.ExecuteAsync(null);

        Assert.DoesNotContain(c.Pagina.Tarjetas, t => t.Id == nuevo.Id);
        Assert.Equal("Cultivo eliminado", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task EliminarCultivo_NoAbreNada_SiNoEsAdministrador()
    {
        var c = await CrearAsync(Rol.Tecnico);

        c.Pagina.EliminarCultivoCommand.Execute(c.Pagina.Tarjetas[0]);

        Assert.Null(c.Dialogos.Actual);
    }

    /// <summary>Registra la última navegación sin crear páginas.</summary>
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
