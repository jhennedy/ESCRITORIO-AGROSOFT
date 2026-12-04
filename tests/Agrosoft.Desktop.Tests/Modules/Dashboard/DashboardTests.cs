using CommunityToolkit.Mvvm.Messaging;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Security;
using LecturaSensor = Agrosoft.Core.Sensors.LecturaSensor;
using PuntoHistorico = Agrosoft.Core.Sensors.PuntoHistorico;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Administrador;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Aprendiz;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Tecnico;
using Agrosoft.Infrastructure.Dashboard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Desktop.Tests.Modules.Dashboard;

public class DashboardTests
{
    private static (DashboardViewModel Dashboard, NavigationService Navegacion) Crear(Rol rol, IDashboardService? servicio = null)
    {
        var sesion = Sesiones.Con(rol);
        var servicios = new ServiceCollection()
            .AddSingleton<ISessionService>(sesion)
            .AddSingleton<IPermissionService, PermissionService>()
            .AddLogging()
            .AddSingleton(servicio ?? new DemoDashboardService())
            .AddSingleton<IPageFactory, PageFactory>()
            .AddSingleton<INavigationService, NavigationService>()
            .AddPagina<DashboardViewModel>(PageKey.Dashboard)
            .BuildServiceProvider();
        var navegacion = (NavigationService)servicios.GetRequiredService<INavigationService>();
        var dashboard = new DashboardViewModel(sesion, servicio ?? new DemoDashboardService(), navegacion,
            NullLogger<DashboardViewModel>.Instance);
        return (dashboard, navegacion);
    }

    [Fact]
    public async Task Administrador_VePanelDeSensoresDelPrototipo()
    {
        var (dashboard, _) = Crear(Rol.Administrador);

        await dashboard.CargarAsync();

        var panel = Assert.IsType<DashboardAdministradorViewModel>(dashboard.Panel);
        Assert.Equal(["Temperatura", "Humedad aire", "Humedad suelo", "Luz"], panel.Variables.Select(v => v.Nombre));
        Assert.All(panel.Variables, v => Assert.Equal("--", v.Valor));
        Assert.Equal(10, panel.TotalSensores);
        Assert.Equal(["Desconectado", "En línea", "Inactivo"], panel.LeyendaConexion.Select(s => s.Nombre));
        Assert.Equal(5, panel.CategoriasAlertas.Count);
        Assert.Equal([1d, 3d], panel.CategoriasAlertas[1].Valores);
        Assert.False(panel.HayMediciones);
        Assert.True(panel.EsDemostracion);
    }

    [Fact]
    public async Task Tecnico_VeKpisYCosechasRecientes()
    {
        var (dashboard, _) = Crear(Rol.Tecnico);

        await dashboard.CargarAsync();

        var panel = Assert.IsType<DashboardTecnicoViewModel>(dashboard.Panel);
        Assert.Equal(["4", "7", "6"], panel.Kpis.Select(k => k.Valor));
        Assert.Equal([PageKey.Unidades, PageKey.Actividades, PageKey.Incidencias], panel.Kpis.Select(k => k.Destino));
        Assert.Equal(4, panel.Cosechas.Count);
        Assert.Equal(new CosechaItem("Tomate Cherry", "Cultivo de Tomate Norte · 2026-07-25", "350 kg"), panel.Cosechas[0]);
    }

    [Fact]
    public async Task Aprendiz_VeTareasYAlertasConElEstiloDelPrototipo()
    {
        var (dashboard, _) = Crear(Rol.Aprendiz);

        await dashboard.CargarAsync();

        var panel = Assert.IsType<DashboardAprendizViewModel>(dashboard.Panel);
        Assert.Equal(["2", "2", "2"], panel.Kpis.Select(k => k.Valor));
        Assert.Equal(PageKey.Calendario, panel.Kpis[0].Destino);
        Assert.Equal(new TareaItem("Aplicar tratamiento fungicida", "Invernadero Principal · 2026-08-10 07:00", "ALTA", true), panel.Tareas[0]);
        Assert.Equal(
            [EstiloAlerta.Informativa, EstiloAlerta.Critica, EstiloAlerta.Critica, EstiloAlerta.Neutra],
            panel.Alertas.Select(a => a.Estilo));
        Assert.Equal("7.8 pH · Cultivo de Lechuga Sur", panel.Alertas[1].Detalle);
    }

    [Fact]
    public async Task ErrorDelServicio_MuestraMensajeSinLanzar()
    {
        var (dashboard, _) = Crear(Rol.Administrador, new DashboardServiceQueFalla());

        await dashboard.CargarAsync();

        Assert.Null(dashboard.Panel);
        Assert.NotNull(dashboard.MensajeError);
        Assert.False(dashboard.EstaCargando);
    }

    [Fact]
    public async Task AbrirModulo_NavegaAlDestinoDelKpi()
    {
        var (dashboard, navegacion) = Crear(Rol.Tecnico);
        await dashboard.CargarAsync();

        dashboard.AbrirModuloCommand.Execute(PageKey.Incidencias);

        Assert.Equal(PageKey.Incidencias, navegacion.PaginaActual);
        Assert.Equal("Contingencias", navegacion.VistaActual?.Titulo);
    }

    [Theory]
    [InlineData(Rol.Administrador, typeof(DashboardAdministradorViewModel))]
    [InlineData(Rol.Tecnico, typeof(DashboardTecnicoViewModel))]
    [InlineData(Rol.Aprendiz, typeof(DashboardAprendizViewModel))]
    public async Task CadaRolTieneSuPropioDashboard(Rol rol, Type esperado)
    {
        var (dashboard, _) = Crear(rol);

        await dashboard.CargarAsync();

        Assert.IsType(esperado, dashboard.Panel);
    }

    private sealed class DashboardServiceQueFalla : IDashboardService
    {
        public Task<ResumenSensores> ObtenerResumenSensoresAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("API caída");

        public Task<ResumenTecnico> ObtenerResumenTecnicoAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("API caída");

        public Task<ResumenAprendiz> ObtenerResumenAprendizAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("API caída");
    }

    private sealed class DashboardFijo(ResumenSensores resumen) : IDashboardService
    {
        public Task<ResumenSensores> ObtenerResumenSensoresAsync(CancellationToken cancellationToken = default) => Task.FromResult(resumen);

        public Task<ResumenTecnico> ObtenerResumenTecnicoAsync(Usuario usuario, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ResumenAprendiz> ObtenerResumenAprendizAsync(Usuario usuario, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private static ResumenSensores Resumen(int enLinea, int desconectados, DateTimeOffset? ultima) =>
        new([], new ConexionSensores(enLinea, desconectados, 0), [], [], EsDemostracion: false, UltimaLectura: ultima);

    [Fact]
    public void Encabezado_dice_si_los_sensores_estan_en_linea()
    {
        var hora = new DateTimeOffset(DateTime.Today.AddHours(2).AddMinutes(17).AddSeconds(12));

        var enLinea = DashboardViewModel.EstadoEncabezado(Resumen(12, 0, hora));
        Assert.Equal("En línea", enLinea.Titulo);
        Assert.StartsWith("12 de 12 sensores · 02:17:12", enLinea.Detalle, StringComparison.Ordinal);
        Assert.True(enLinea.EnLinea);

        Assert.Equal(("Sin conexión", false), (DashboardViewModel.EstadoEncabezado(Resumen(0, 3, hora)).Titulo, DashboardViewModel.EstadoEncabezado(Resumen(0, 3, hora)).EnLinea));
        Assert.Equal(("Sin sensores", "Regístralos en Sensores IoT"), (DashboardViewModel.EstadoEncabezado(Resumen(0, 0, null)).Titulo, DashboardViewModel.EstadoEncabezado(Resumen(0, 0, null)).Detalle));
    }

    [Fact]
    public async Task Con_datos_reales_el_dashboard_avisa_a_la_barra_superior()
    {
        var mensajero = new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger();
        Agrosoft.Desktop.Shared.Messages.EstadoSensoresMessage? recibido = null;
        mensajero.Register<Agrosoft.Desktop.Shared.Messages.EstadoSensoresMessage>(this, (_, m) => recibido = m);
        var anterior = DashboardViewModel.IntervaloEnVivo;
        DashboardViewModel.IntervaloEnVivo = TimeSpan.Zero;
        try
        {
            var dashboard = new DashboardViewModel(Sesiones.Con(Rol.Administrador), new DashboardFijo(Resumen(6, 0, DateTimeOffset.Now)),
                Crear(Rol.Administrador).Navegacion, NullLogger<DashboardViewModel>.Instance, mensajero);

            await dashboard.CargarAsync();

            Assert.Equal("En línea", recibido?.Titulo);
            Assert.False(Assert.IsType<DashboardAdministradorViewModel>(dashboard.Panel).EsDemostracion);
            dashboard.Dispose();
        }
        finally
        {
            DashboardViewModel.IntervaloEnVivo = anterior;
        }
    }

    [Fact]
    public async Task Con_datos_de_demostracion_la_barra_superior_no_cambia()
    {
        var mensajero = new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger();
        var recibidos = 0;
        mensajero.Register<Agrosoft.Desktop.Shared.Messages.EstadoSensoresMessage>(this, (_, _) => recibidos++);
        var dashboard = new DashboardViewModel(Sesiones.Con(Rol.Administrador), new DemoDashboardService(), Crear(Rol.Administrador).Navegacion,
            NullLogger<DashboardViewModel>.Instance, mensajero);

        await dashboard.CargarAsync();

        Assert.Equal(0, recibidos);
        dashboard.Dispose();
    }

    [Fact]
    public void Tarjetas_de_sensores_muestran_un_decimal_y_miles_con_punto()
    {
        var panel = new DashboardAdministradorViewModel(new ResumenSensores(
            [new("Temperatura", "°C", 28.24), new("Humedad aire", "%", 67.3), new("Humedad suelo", "%", 0), new("Luz", "lux", 25629)],
            new ConexionSensores(4, 0, 0), [], [], EsDemostracion: false));

        Assert.Equal(["28,2", "67,3", "0", "25.629"], panel.Variables.Select(v => v.Valor));
    }

    [Fact]
    public async Task Lecturas_en_tiempo_real_muestra_minimo_maximo_y_fuera_de_umbral()
    {
        var panel = new DashboardAdministradorViewModel(new ResumenSensores([], new ConexionSensores(1, 0, 0), [], [], EsDemostracion: false,
            Lecturas24h: [new LecturasVariable("Temperatura", "Temperatura tomate", "°C", 28.2, 17.5, 31, 18, 30, 2, 60,
                              [new LecturaSensor(new DateTime(2026, 12, 4, 9, 5, 0), 25), new LecturaSensor(new DateTime(2026, 12, 4, 9, 6, 0), 31)]),
                          new LecturasVariable("Luz", "Luminosidad tomate", "lux", 24, 24, 24, 1000, 60000, 0, 0)]));

        var t = panel.Lecturas24h[0];
        Assert.Equal(("28,2 °C", "17,5 °C", "31 °C", "18 – 30 °C", "2 de 60", true), (t.Ahora, t.Minimo, t.Maximo, t.Rango, t.Fuera, t.HayFuera));
        Assert.Equal(("1.000 – 60.000 lux", "Sin lecturas", false), (panel.Lecturas24h[1].Rango, panel.Lecturas24h[1].Fuera, panel.Lecturas24h[1].HayFuera));
        Assert.False(panel.MostrarSinLecturas);
        Assert.Same(t, panel.Seleccionada);
        Assert.Equal([new PuntoHistorico("09:05", 25), new PuntoHistorico("09:06", 31)], t.Puntos);
        Assert.Equal((18d, 30d, "°C"), (t.RangoMinimo, t.RangoMaximo, t.Unidad));
        Assert.False(panel.Lecturas24h[1].HayPuntos);

        // Al refrescar se conserva la variable que el usuario eligió para la gráfica.
        var refrescado = new DashboardAdministradorViewModel(new ResumenSensores([], new ConexionSensores(1, 0, 0), [], [], EsDemostracion: false,
            Lecturas24h: panel.Lecturas24h.Select(l => new LecturasVariable(l.Variable, l.Sensor, l.Unidad, 1, 1, 1, 0, 2, 0, 1)).ToList()), "Luz");
        Assert.Equal("Luz", refrescado.Seleccionada?.Variable);

        var vacio = new DashboardAdministradorViewModel(new ResumenSensores([], new ConexionSensores(0, 0, 0), [], [], EsDemostracion: false));
        Assert.True(vacio.MostrarSinLecturas);
        Assert.False(new DashboardAdministradorViewModel(await new DemoDashboardService().ObtenerResumenSensoresAsync()).MostrarSinLecturas);
    }
}
