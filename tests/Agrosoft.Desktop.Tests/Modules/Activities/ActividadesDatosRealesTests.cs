using Agrosoft.Core.Activities;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Activities.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Activities;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Activities;

/// <summary>
/// Actividades con datos reales (modo API): la pantalla se comporta como el prototipo (calendario en agosto de 2026,
/// modal «Nueva reserva», mismos avisos) pero usa las opciones, el historial y las evidencias del servidor.
/// </summary>
public class ActividadesDatosRealesTests
{
    private static readonly OrigenDatos Real = new(true, [typeof(IActividadesService)], [typeof(IActividadesService)]);

    /// <summary>Datos de demostración con lo que solo trae el servidor: historial real y opciones propias.</summary>
    private sealed class ServidorFalso : IActividadesService
    {
        private readonly DemoActividadesService _datos = new();

        public static readonly OpcionesActividad Opciones = new(["Lote Norte"], ["Sin sublote"], ["Café"], ["Tomás Rojas", "Ana Pérez"]);

        public List<string> Evidencias { get; } = [];

        public Task<IReadOnlyList<Actividad>> ObtenerActividadesAsync(CancellationToken cancellationToken = default) => _datos.ObtenerActividadesAsync(cancellationToken);

        public Task<Actividad?> ObtenerActividadAsync(string id, CancellationToken cancellationToken = default) => _datos.ObtenerActividadAsync(id, cancellationToken);

        public async Task<DetalleActividad> ObtenerDetalleAsync(string id, CancellationToken cancellationToken = default) =>
            await _datos.ObtenerDetalleAsync(id, cancellationToken) with
            {
                Historial = [new CambioActividad("Estado cambiado a En progreso", "Cambió: estado.", "Inicio de labores", "Tomás Rojas", new DateTime(2026, 12, 1, 8, 15, 0))],
            };

        public Task<Actividad> RegistrarAsync(Actividad actividad, DetalleActividad detalle, CancellationToken cancellationToken = default) => _datos.RegistrarAsync(actividad, detalle, cancellationToken);

        public Task GuardarActividadAsync(Actividad actividad, CancellationToken cancellationToken = default) => _datos.GuardarActividadAsync(actividad, cancellationToken);

        public Task GuardarDetalleAsync(string id, DetalleActividad detalle, CancellationToken cancellationToken = default) => _datos.GuardarDetalleAsync(id, detalle, cancellationToken);

        public Task CambiarEstadoAsync(string id, EstadoActividad estado, string motivo, CancellationToken cancellationToken = default) => _datos.CambiarEstadoAsync(id, estado, motivo, cancellationToken);

        public Task<IReadOnlyList<InsumoReservable>> ObtenerInsumosReservablesAsync(CancellationToken cancellationToken = default) => _datos.ObtenerInsumosReservablesAsync(cancellationToken);

        public Task<IReadOnlyList<HerramientaReservable>> ObtenerHerramientasReservablesAsync(CancellationToken cancellationToken = default) => _datos.ObtenerHerramientasReservablesAsync(cancellationToken);

        public Task<OpcionesActividad> ObtenerOpcionesAsync(CancellationToken cancellationToken = default) => Task.FromResult(Opciones);

        public Task AgregarEvidenciaAsync(string id, string rutaImagen, CancellationToken cancellationToken = default)
        {
            Evidencias.Add(rutaImagen);
            return Task.CompletedTask;
        }
    }

    private sealed class SelectorFalso(string? ruta) : ISelectorArchivos
    {
        public string? SeleccionarImagen() => ruta;

        public string? GuardarComo(string nombreSugerido, string filtro) => null;
    }

    private sealed record Contexto(ActividadesViewModel Pagina, ServidorFalso Datos, DemoFinanzasService Finanzas, DialogService Dialogos, Notificador Notificador);

    private static async Task<Contexto> CrearAsync(Rol rol, string? foto = null)
    {
        var datos = new ServidorFalso();
        var finanzas = new DemoFinanzasService(DemoFinanzasService.TransaccionesPrototipo);
        var dialogos = new DialogService();
        var notificador = new Notificador();
        var pagina = new ActividadesViewModel(
            datos, new DemoReservasInventarioService(), finanzas, Sesiones.Con(rol), new PermissionService(), dialogos, notificador,
            new ContextoCultivoService(new DemoTerritorioService()), new SelectorFalso(foto), Real);
        pagina.Inicializar(PageKey.Actividades, null);
        await pagina.CargarAsync();
        return new(pagina, datos, finanzas, dialogos, notificador);
    }

    [Fact]
    public async Task Calendario_EmpiezaEnAgostoDe2026ComoElPrototipo()
    {
        var c = await CrearAsync(Rol.Administrador);

        Assert.Equal("Agosto de 2026", c.Pagina.TituloCalendario);

        c.Pagina.Rango = RangoCalendario.Semana;

        Assert.Equal(new DateOnly(2026, 8, 3), c.Pagina.Dias[0].Fecha);
    }

    [Fact]
    public async Task Registrar_UsaLotesCultivosYPersonalDelServidor()
    {
        var c = await CrearAsync(Rol.Tecnico);

        await c.Pagina.RegistrarCommand.ExecuteAsync(null);

        var formulario = Assert.IsType<ActividadFormularioViewModel>(c.Dialogos.Actual);
        Assert.Equal(["Lote Norte"], formulario.Lotes);
        Assert.Equal(["Café"], formulario.Cultivos);
        Assert.Equal(["Tomás Rojas", "Ana Pérez"], formulario.Personal);
        Assert.Equal("Tomás Rojas", formulario.Responsables[0].Persona);
    }

    [Fact]
    public async Task Detalle_MuestraElHistorialRealSinNombresDeEjemplo()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas[0]);
        var detalle = c.Pagina.Detalle!;

        var entrada = Assert.Single(detalle.Historial);
        Assert.Equal(("Estado cambiado a En progreso", "Inicio de labores", "Tomás Rojas · 01 dic 2026 · 08:15", true),
            (entrada.Titulo, entrada.Motivo, entrada.Pie, entrada.Actual));
        Assert.Equal("Estado cambiado a En progreso", detalle.TituloUltimoCambio);
        Assert.Equal("Tomás Rojas · 01 dic 2026 a las 08:15", detalle.PieUltimoCambio);
        Assert.DoesNotContain("Laura Gómez", detalle.PieUltimoCambio, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detalle_AgregarReserva_AbreElModalNuevaReservaComoElPrototipo()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas.Single(f => f.Actividad.Id == "3"));
        var detalle = c.Pagina.Detalle!;

        await detalle.AgregarReservaInsumoCommand.ExecuteAsync(null);
        Assert.IsType<NuevaReservaViewModel>(c.Dialogos.Actual);
        c.Dialogos.Cerrar();

        await detalle.AgregarReservaHerramientaCommand.ExecuteAsync(null);
        Assert.IsType<NuevaReservaViewModel>(c.Dialogos.Actual);
    }

    [Fact]
    public async Task Detalle_GuardarUsoReal_MuestraElAvisoDelPrototipo()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas.Single(f => f.Actividad.Id == "3"));

        await c.Pagina.Detalle!.GuardarUsoCommand.ExecuteAsync(null);

        Assert.Equal("Uso real de insumos guardado", c.Notificador.Mensaje);
    }

    [Fact]
    public async Task Completar_NoRegistraEgresoDeDemostracion()
    {
        var c = await CrearAsync(Rol.Administrador);
        var antes = (await c.Finanzas.ObtenerTransaccionesAsync()).Count;
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas.Single(f => f.Actividad.Id == "3"));
        var detalle = c.Pagina.Detalle!;

        detalle.CambiarEstadoCommand.Execute(null);
        var modal = Assert.IsType<CambiarEstadoActividadViewModel>(c.Dialogos.Actual);
        modal.Estado = EstadoActividad.Completada;
        modal.Motivo = "Recorrido terminado";
        await modal.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Completada", detalle.Estado.Texto);
        Assert.Equal(antes, (await c.Finanzas.ObtenerTransaccionesAsync()).Count);
    }

    [Fact]
    public async Task Fotografia_SeEnviaAlServidor()
    {
        var c = await CrearAsync(Rol.Administrador, foto: @"C:\fotos\antes.jpg");
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas[0]);

        await c.Pagina.Detalle!.CargarFotografiasCommand.ExecuteAsync(null);

        Assert.Equal([@"C:\fotos\antes.jpg"], c.Datos.Evidencias);
        Assert.Contains(c.Pagina.Detalle!.Evidencias, e => e.Leyenda == "antes.jpg" && e.Cargada);
    }

    [Fact]
    public void Pagina_NoSeMarcaComoDemostracionPorRecibirFinanzas() =>
        Assert.False(Agrosoft.Desktop.Modules.Shell.ViewModels.ShellViewModel.UsaDatosSimulados(
            typeof(ActividadesViewModel),
            new OrigenDatos(true,
                [typeof(IActividadesService), typeof(IReservasInventarioService), typeof(Agrosoft.Core.Finance.IFinanzasService)],
                [typeof(IActividadesService), typeof(IReservasInventarioService)])));
}
