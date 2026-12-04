using Agrosoft.Core.Activities;
using Agrosoft.Core.Common;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Dashboard;
using Agrosoft.Infrastructure.Tests.Reports;
using AlertaDeSensor = Agrosoft.Core.Sensors.AlertaSensor;
using EstadoDashboard = Agrosoft.Core.Dashboard.EstadoSensor;
using EstadoLectura = Agrosoft.Core.Sensors.EstadoSensor;

namespace Agrosoft.Infrastructure.Tests.Dashboard;

/// <summary>Dashboard armado con los servicios conectados (sensores, territorio, actividades, tareas, fitosanitario, cosechas).</summary>
public class ApiDashboardServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.ToLocalTime().DateTime);

    private static readonly Usuario Tecnico = new("5", "Tecnico", "Prueba", "t@x.co", "1", "3", Rol.Tecnico, EstadoUsuario.Activo);
    private static readonly Usuario Aprendiz = new("7", "Ana", "Ruiz", "a@x.co", "2", "3", Rol.Aprendiz, EstadoUsuario.Activo);

    private static Task<IReadOnlyList<T>> Lista<T>(params T[] items) => Task.FromResult<IReadOnlyList<T>>(items);

    private static Sensor Sensor(string id, string tipo, double valor, double min, double max, EstadoLectura estado, bool activo = true, int hace = 10) => new(
        id, $"{tipo} {id}", "C-" + id, "UP · Lote 1 · Tomate", "UP Técnico", "Lote 1", tipo, valor, tipo == "Temperatura" ? "°C" : "%", min, max, estado,
        "Hace 10 s", [], "MQTT", "t/" + id, "", "EMQX", activo, "Sin sublote", "Tomate", UltimaLectura: Ahora.AddSeconds(-hace));

    private static AlertaDeSensor Alerta(string lote, string tipo, int diasAtras) =>
        new(Ahora.ToLocalTime().DateTime.AddDays(-diasAtras), "S", lote, "—", "1", "2", tipo, "Admin", true);

    private static ApiDashboardService Servicio(
        IReadOnlyList<Sensor>? sensores = null, IReadOnlyList<AlertaDeSensor>? alertas = null, bool sensoresSinPermiso = false,
        IReadOnlyList<UnidadProductiva>? unidades = null, IReadOnlyList<Actividad>? actividades = null, IReadOnlyList<Tarea>? tareas = null,
        IReadOnlyList<Contingencia>? contingencias = null, IReadOnlyList<Cosecha>? cosechas = null,
        Dictionary<string, IReadOnlyList<LecturaSensor>>? lecturasDelDia = null)
    {
        Func<object?[], object?> sens = sensoresSinPermiso
            ? _ => Task.FromException<IReadOnlyList<Sensor>>(new ServicioDatosException(ErroresDatos.SinPermiso))
            : _ => Task.FromResult(sensores ?? []);
        return new ApiDashboardService(
            ApiReportesServiceTests.Falso<ISensoresService>.Crear(new()
            {
                ["ObtenerSensoresAsync"] = sens,
                ["ObtenerAlertasAsync"] = _ => Task.FromResult(alertas ?? []),
                ["ObtenerLecturasDelDiaAsync"] = a => Task.FromResult(lecturasDelDia?.GetValueOrDefault((string)a[0]!) ?? (IReadOnlyList<LecturaSensor>)[]),
            }),
            ApiReportesServiceTests.Falso<ITerritorioService>.Crear(new() { ["ObtenerUnidadesAsync"] = _ => Task.FromResult(unidades ?? []) }),
            ApiReportesServiceTests.Falso<IActividadesService>.Crear(new() { ["ObtenerActividadesAsync"] = _ => Task.FromResult(actividades ?? []) }),
            ApiReportesServiceTests.Falso<ITareasService>.Crear(new() { ["ObtenerTareasAsync"] = _ => Task.FromResult(tareas ?? []) }),
            ApiReportesServiceTests.Falso<IFitosanitarioService>.Crear(new() { ["ObtenerContingenciasAsync"] = _ => Task.FromResult(contingencias ?? []) }),
            ApiReportesServiceTests.Falso<ICosechasService>.Crear(new() { ["ObtenerCosechasAsync"] = _ => Task.FromResult(cosechas ?? []) }),
            new RelojFijo(Ahora));
    }

    [Fact]
    public async Task El_panel_de_sensores_usa_los_ultimos_valores_reales()
    {
        var servicio = Servicio(
            sensores:
            [
                Sensor("1", "Temperatura", 27.9, 18, 30, EstadoLectura.EnRango),
                Sensor("2", "Humedad relativa", 68, 60, 85, EstadoLectura.EnRango),
                Sensor("3", "Humedad del suelo", 0, 35, 70, EstadoLectura.FueraDeRango, hace: 5),
                Sensor("4", "Luminosidad", 24, 1000, 60000, EstadoLectura.FueraDeRango),
                Sensor("5", "Gas", 11, 0, 30, EstadoLectura.Desconectado),
                Sensor("6", "Radiación UV", 0, 0, 8, EstadoLectura.EnRango, activo: false),
            ],
            alertas: [Alerta("Lote 1", "Déficit", 0), Alerta("Lote 1", "Exceso", 1), Alerta("Lote 2", "Déficit", 2), Alerta("Lote 9", "Déficit", 30)]);

        var r = await servicio.ObtenerResumenSensoresAsync();

        Assert.False(r.EsDemostracion);
        Assert.Equal([27.9, 68, 0, 24], r.Variables.Select(v => v.Valor));
        Assert.Equal((4, 1, 1), (r.Conexion.EnLinea, r.Conexion.Desconectados, r.Conexion.Inactivos));
        Assert.Equal([new AlertasLote("Lote 1", 1, 1), new AlertasLote("Lote 2", 0, 1)], r.AlertasPorLote);
        Assert.Equal(Ahora.AddSeconds(-5), r.UltimaLectura);

        // Primero lo que está fuera de rango; el sensor inactivo no aparece.
        Assert.Equal(["Humedad del suelo 3", "Luminosidad 4"], r.Mediciones.Take(2).Select(m => m.Sensor));
        Assert.DoesNotContain(r.Mediciones, m => m.Sensor == "Radiación UV 6");
        var suelo = r.Mediciones[0];
        Assert.Equal(("0 %", "35 – 70 %", EstadoDashboard.Critico), (suelo.Medicion, suelo.Limite, suelo.Estado));
    }

    [Fact]
    public async Task Sin_sensores_las_variables_quedan_sin_valor()
    {
        var r = await Servicio().ObtenerResumenSensoresAsync();

        Assert.All(r.Variables, v => Assert.Null(v.Valor));
        Assert.Equal(0, r.Conexion.Total);
        Assert.Empty(r.Mediciones);
        Assert.Null(r.UltimaLectura);
    }

    [Theory]
    [InlineData(31, EstadoLectura.FueraDeRango, EstadoDashboard.Advertencia)]
    [InlineData(40, EstadoLectura.FueraDeRango, EstadoDashboard.Critico)]
    [InlineData(25, EstadoLectura.EnRango, EstadoDashboard.Normal)]
    [InlineData(25, EstadoLectura.Desconectado, EstadoDashboard.SinConexion)]
    public void El_estado_depende_de_cuanto_sale_del_rango(double valor, EstadoLectura estado, EstadoDashboard esperado) =>
        Assert.Equal(esperado, ApiDashboardService.EstadoDe(Sensor("1", "Temperatura", valor, 18, 30, estado)));

    [Fact]
    public async Task El_tecnico_ve_sus_unidades_actividades_abiertas_incidencias_y_cosechas()
    {
        UnidadProductiva Unidad(string id, string? responsableId, string responsable) =>
            new(id, "UP " + id, "", responsableId, responsable, EstadoUnidad.Activa, Hoy, 1, 0, 1, 1);
        Actividad Act(string unidad, EstadoActividad estado) =>
            new("a", "Riego", unidad, "UP", "L", "C", "Riego", "", Hoy, new TimeOnly(8, 0), "X", "", [], [], 0, estado, 0);
        Contingencia Inc(string unidad, EstadoContingencia estado) =>
            new("c", "Plaga", unidad, "UP", "Plaga", "L", Hoy, "", GravedadContingencia.Media, estado, "X", 0);
        Cosecha Cos(string unidad, int dias, double kg) =>
            new("k", unidad, "UP " + unidad, "Tomate", kg, "kg", Hoy.AddDays(-dias), "X", CalidadCosecha.Buena, "");

        var r = await Servicio(
            unidades: [Unidad("1", "5", "Tecnico Prueba"), Unidad("2", null, "tecnico prueba"), Unidad("3", "9", "Otra Persona")],
            actividades: [Act("1", EstadoActividad.Pendiente), Act("2", EstadoActividad.EnProgreso), Act("1", EstadoActividad.Completada), Act("3", EstadoActividad.Pendiente)],
            contingencias: [Inc("1", EstadoContingencia.Activa), Inc("2", EstadoContingencia.Resuelta), Inc("3", EstadoContingencia.Activa)],
            cosechas: [Cos("1", 3, 100), Cos("2", 1, 50), Cos("3", 0, 999)]).ObtenerResumenTecnicoAsync(Tecnico);

        Assert.Equal((2, 2, 1, false), (r.Unidades, r.Actividades, r.Incidencias, r.EsDemostracion));
        Assert.Equal([50m, 100m], r.CosechasRecientes.Select(c => c.Cantidad));
    }

    [Fact]
    public async Task El_aprendiz_ve_sus_tareas_proximas_y_las_alertas_aunque_no_vea_sensores()
    {
        Tarea T(string titulo, int dias, EstadoTarea estado, string responsable = "Ana Ruiz", string unidad = "UP 1") =>
            new(titulo, titulo, "", unidad, responsable, Hoy.AddDays(dias), new TimeOnly(7, 0), PrioridadTareaCalendario.Alta, estado);

        var r = await Servicio(
            sensoresSinPermiso: true,
            tareas: [T("Ayer", -1, EstadoTarea.Vencida), T("Hoy", 0, EstadoTarea.Pendiente), T("Mañana", 1, EstadoTarea.EnProgreso, unidad: "UP 2"),
                     T("Hecha", 0, EstadoTarea.Completada), T("Ajena", 0, EstadoTarea.Pendiente, responsable: "Otro")],
            contingencias: [new("c", "Plaga", "1", "UP 1", "Plaga", "L", Hoy, "", GravedadContingencia.Media, EstadoContingencia.Activa, "ana ruiz", 0)])
            .ObtenerResumenAprendizAsync(Aprendiz);

        Assert.Equal((3, 2, 1), (r.TareasPendientes, r.Unidades, r.IncidenciasRegistradas));
        Assert.Equal(["Hoy", "Mañana"], r.TareasDeHoy.Select(t => t.Titulo));
        Assert.Equal(PrioridadTarea.Alta, r.TareasDeHoy[0].Prioridad);
        Assert.Empty(r.AlertasSensores);
    }

    [Fact]
    public async Task Las_alertas_del_aprendiz_son_los_sensores_fuera_de_rango_o_sin_conexion()
    {
        var r = await Servicio(sensores:
        [
            Sensor("1", "Temperatura", 25, 18, 30, EstadoLectura.EnRango),
            Sensor("2", "Temperatura", 31, 18, 30, EstadoLectura.FueraDeRango),
            Sensor("3", "Temperatura", 50, 18, 30, EstadoLectura.FueraDeRango),
            Sensor("4", "Temperatura", 20, 18, 30, EstadoLectura.Desconectado),
        ]).ObtenerResumenAprendizAsync(Aprendiz);

        Assert.Equal([("Temperatura 3", EstadoDashboard.Critico), ("Temperatura 2", EstadoDashboard.Advertencia), ("Temperatura 4", EstadoDashboard.SinConexion)],
            r.AlertasSensores.Select(a => (a.Nombre, a.Estado)));
    }

    [Fact]
    public async Task Sin_conexion_con_el_servidor_el_error_se_informa()
    {
        var servicio = new ApiDashboardService(
            ApiReportesServiceTests.Falso<ISensoresService>.Crear(new()
            {
                ["ObtenerSensoresAsync"] = _ => Task.FromException<IReadOnlyList<Sensor>>(new ServicioDatosException(ErroresDatos.SinConexion)),
            }),
            ApiReportesServiceTests.Falso<ITerritorioService>.Crear([]), ApiReportesServiceTests.Falso<IActividadesService>.Crear([]),
            ApiReportesServiceTests.Falso<ITareasService>.Crear([]), ApiReportesServiceTests.Falso<IFitosanitarioService>.Crear([]),
            ApiReportesServiceTests.Falso<ICosechasService>.Crear([]));

        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.ObtenerResumenSensoresAsync());
    }

    [Fact]
    public async Task Lecturas_en_tiempo_real_resume_las_ultimas_24_horas_de_cada_variable()
    {
        LecturaSensor L(double valor, int minutosAtras) => new(Ahora.AddMinutes(-minutosAtras).ToLocalTime().DateTime, valor);
        var r = await Servicio(
            sensores:
            [
                Sensor("1", "Temperatura", 28.2, 18, 30, EstadoLectura.EnRango),
                Sensor("9", "Temperatura", 99, 18, 30, EstadoLectura.Desconectado),
                Sensor("3", "Humedad del suelo", 0, 35, 70, EstadoLectura.FueraDeRango),
            ],
            lecturasDelDia: new() { ["1"] = [L(28.2, 0), L(31, 1), L(17.5, 2), L(25, 3)] }).ObtenerResumenSensoresAsync();

        Assert.Equal(
            [new LecturasVariable("Temperatura", "Temperatura 1", "°C", 28.2, 17.5, 31, 18, 30, 2, 4),
             new LecturasVariable("Humedad suelo", "Humedad del suelo 3", "%", 0, 0, 0, 35, 70, 0, 0)],
            r.Lecturas24h!.Select(l => l with { Recientes = null }));
        // Para la gráfica: de la más antigua a la más nueva.
        Assert.Equal([25, 17.5, 31, 28.2], r.Lecturas24h![0].Recientes!.Select(l => l.Valor));
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
