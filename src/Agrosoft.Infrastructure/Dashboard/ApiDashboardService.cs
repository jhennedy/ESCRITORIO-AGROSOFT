using System.Globalization;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Common;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using AlertaDashboard = Agrosoft.Core.Dashboard.AlertaSensor;
using ConexionSensores = Agrosoft.Core.Dashboard.ConexionSensores;
using EstadoDashboard = Agrosoft.Core.Dashboard.EstadoSensor;
using EstadoLectura = Agrosoft.Core.Sensors.EstadoSensor;

namespace Agrosoft.Infrastructure.Dashboard;

/// <summary>
/// Dashboard con los datos de la base de datos. El backend no tiene un endpoint de resumen: se arma, como Reportes,
/// con los servicios ya conectados (sensores, territorio, actividades, tareas, fitosanitario y cosechas).
/// </summary>
/// <remarks>
/// «Mis …» se decide por el usuario de la sesión: las unidades de las que es responsable y las tareas, actividades e
/// incidencias a su nombre. Si el rol no tiene permiso para una parte (por ejemplo, el aprendiz con los sensores),
/// esa parte queda vacía en vez de impedir el Dashboard.
/// </remarks>
public sealed class ApiDashboardService(
    ISensoresService sensores,
    ITerritorioService territorio,
    IActividadesService actividades,
    ITareasService tareas,
    IFitosanitarioService fitosanitario,
    ICosechasService cosechas,
    TimeProvider? reloj = null) : IDashboardService
{
    /// <summary>Alertas que cuenta la gráfica «Alertas por lote y tipo».</summary>
    internal static readonly TimeSpan VentanaAlertas = TimeSpan.FromDays(7);

    /// <summary>Filas del registro de mediciones.</summary>
    internal const int MaxMediciones = 12;

    private const int MaxCosechas = 4;
    private const int MaxTareas = 5;

    private static readonly CultureInfo Co = CultureInfo.GetCultureInfo("es-CO");

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    // ── Administrador: panel de sensores ──

    public async Task<ResumenSensores> ObtenerResumenSensoresAsync(CancellationToken cancellationToken = default)
    {
        var lista = await sensores.ObtenerSensoresAsync(cancellationToken);
        var alertas = await Intentar(() => sensores.ObtenerAlertasAsync(cancellationToken), []);
        var desde = _reloj.GetLocalNow().DateTime - VentanaAlertas;

        var elegidos = new (string Nombre, string Unidad, Sensor? Sensor)[]
        {
            ("Temperatura", "°C", Representante(lista, "temperatura")),
            ("Humedad aire", "%", Representante(lista, "humedad relativa", "humedad del aire", "humedad aire")),
            ("Humedad suelo", "%", Representante(lista, "humedad del suelo", "humedad suelo", "suelo")),
            ("Luz", "lux", Representante(lista, "luminosidad", "luz")),
        };
        var variables = elegidos
            .Select(e => new LecturaVariable(e.Nombre, string.IsNullOrWhiteSpace(e.Sensor?.Medida) ? e.Unidad : e.Sensor.Medida, e.Sensor?.Valor))
            .ToList();

        var lecturas24h = new List<LecturasVariable>();
        foreach (var (nombre, unidad, sensor) in elegidos)
        {
            if (sensor is null)
            {
                continue;
            }

            var dia = await LecturasDelDiaAsync(sensor.Id, cancellationToken);
            var valores = dia.Select(l => l.Valor).DefaultIfEmpty(sensor.Valor).ToList();
            lecturas24h.Add(new LecturasVariable(nombre, sensor.Nombre, string.IsNullOrWhiteSpace(sensor.Medida) ? unidad : sensor.Medida, sensor.Valor,
                valores.Min(), valores.Max(), sensor.Minimo, sensor.Maximo,
                dia.Count(l => l.Valor < sensor.Minimo || l.Valor > sensor.Maximo), dia.Count,
                Recientes(dia, sensor)));
        }

        var conexion = new ConexionSensores(
            EnLinea: lista.Count(s => s.Activo && s.Estado != EstadoLectura.Desconectado),
            Desconectados: lista.Count(s => s.Activo && s.Estado == EstadoLectura.Desconectado),
            Inactivos: lista.Count(s => !s.Activo));

        var porLote = alertas
            .Where(a => a.Fecha >= desde)
            .GroupBy(a => a.Lote, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AlertasLote(g.Key,
                SobreMaximo: g.Count(a => a.Tipo.Equals("Exceso", StringComparison.OrdinalIgnoreCase)),
                BajoMinimo: g.Count(a => a.Tipo.Equals("Déficit", StringComparison.OrdinalIgnoreCase))))
            .Where(a => a.Total > 0)
            .OrderByDescending(a => a.Total)
            .ThenBy(a => a.Lote, StringComparer.Create(Co, true))
            .ToList();

        // Registro de mediciones: el último valor de cada sensor activo, primero los que están fuera de rango.
        var mediciones = lista
            .Where(s => s.Activo && s.UltimaLectura is not null)
            .OrderBy(s => s.Estado == EstadoLectura.FueraDeRango ? 0 : s.Estado == EstadoLectura.EnRango ? 1 : 2)
            .ThenByDescending(s => s.UltimaLectura)
            .Take(MaxMediciones)
            .Select(s =>
            {
                var local = s.UltimaLectura!.Value.ToLocalTime();
                return new MedicionSensor(s.Nombre, s.Tipo, $"{s.ValorTexto} {s.Medida}".Trim(),
                    $"{Numero(s.Minimo)} – {Numero(s.Maximo)} {s.Medida}".Trim(),
                    DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime), EstadoDe(s));
            })
            .ToList();

        return new ResumenSensores(variables, conexion, porLote, mediciones, EsDemostracion: false,
            UltimaLectura: lista.Max(s => s.UltimaLectura), Lecturas24h: lecturas24h);
    }

    /// <summary>Lecturas por punto de la gráfica en tiempo real.</summary>
    internal const int PuntosGrafica = 30;

    /// <summary>
    /// Las últimas <see cref="PuntosGrafica"/> lecturas guardadas, de la más antigua a la más nueva. El backend guarda una
    /// por minuto; si el valor actual del sensor es más nuevo que la última guardada, se agrega al final para que la
    /// gráfica avance en cada refresco (cada 10 s).
    /// </summary>
    private static List<LecturaSensor> Recientes(IReadOnlyList<LecturaSensor> dia, Sensor sensor)
    {
        var recientes = dia.OrderByDescending(l => l.Fecha).Take(PuntosGrafica).Reverse().ToList();
        if (sensor.UltimaLectura is { } ultima)
        {
            var fecha = ultima.ToLocalTime().DateTime;
            if (recientes.Count == 0 || fecha > recientes[^1].Fecha)
            {
                recientes.Add(new LecturaSensor(fecha, sensor.Valor));
                if (recientes.Count > PuntosGrafica)
                {
                    recientes.RemoveAt(0);
                }
            }
        }

        return recientes;
    }

    /// <summary>El sensor que representa la variable: el conectado de ese tipo con la lectura más reciente.</summary>
    private static Sensor? Representante(IReadOnlyList<Sensor> lista, params string[] tipos) =>
        lista
            .Where(s => s.Activo && s.Estado != EstadoLectura.Desconectado && tipos.Any(t => s.Tipo.Contains(t, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => s.UltimaLectura)
            .FirstOrDefault();

    /// <summary>
    /// Lecturas de 24 h de un sensor. El panel se refresca cada 10 s pero el backend guarda una lectura por minuto:
    /// se reutilizan durante <see cref="CacheLecturas"/> para no pedir el día completo en cada refresco.
    /// </summary>
    private async Task<IReadOnlyList<LecturaSensor>> LecturasDelDiaAsync(string sensorId, CancellationToken cancellationToken)
    {
        var ahora = _reloj.GetUtcNow();
        if (_lecturas.TryGetValue(sensorId, out var guardadas) && ahora - guardadas.Fecha < CacheLecturas)
        {
            return guardadas.Lecturas;
        }

        var lecturas = await Intentar(() => sensores.ObtenerLecturasDelDiaAsync(sensorId, cancellationToken), []);
        _lecturas[sensorId] = (ahora, lecturas);
        return lecturas;
    }

    internal static readonly TimeSpan CacheLecturas = TimeSpan.FromSeconds(60);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (DateTimeOffset Fecha, IReadOnlyList<LecturaSensor> Lecturas)> _lecturas = new();

    /// <summary>Fuera de rango por más de un 25 % del ancho del rango = crítico; un poco fuera = advertencia.</summary>
    internal static EstadoDashboard EstadoDe(Sensor s)
    {
        if (!s.Activo || s.Estado == EstadoLectura.Desconectado)
        {
            return EstadoDashboard.SinConexion;
        }

        if (s.Estado == EstadoLectura.EnRango)
        {
            return EstadoDashboard.Normal;
        }

        var ancho = Math.Max(Math.Abs(s.Maximo - s.Minimo), 1e-9);
        var fuera = s.Valor > s.Maximo ? s.Valor - s.Maximo : s.Minimo - s.Valor;
        return fuera > ancho * 0.25 ? EstadoDashboard.Critico : EstadoDashboard.Advertencia;
    }

    // ── Encargado técnico ──

    public async Task<ResumenTecnico> ObtenerResumenTecnicoAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        var misUnidades = (await territorio.ObtenerUnidadesAsync(cancellationToken)).Where(u => EsMia(u, usuario)).ToList();
        var ids = misUnidades.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);

        var listaActividades = await Intentar(() => actividades.ObtenerActividadesAsync(cancellationToken), []);
        var contingencias = await Intentar(() => fitosanitario.ObtenerContingenciasAsync(cancellationToken), []);
        var listaCosechas = await Intentar(() => cosechas.ObtenerCosechasAsync(cancellationToken), []);

        var recientes = listaCosechas
            .Where(c => ids.Contains(c.UnidadId))
            .OrderByDescending(c => c.Fecha)
            .Take(MaxCosechas)
            .Select(c => new CosechaReciente(c.Cultivo, c.Unidad, c.Fecha, (decimal)c.Cantidad, c.UnidadMedida))
            .ToList();

        return new ResumenTecnico(
            Unidades: misUnidades.Count,
            Actividades: listaActividades.Count(a => ids.Contains(a.UnidadId) && a.Estado != EstadoActividad.Completada),
            Incidencias: contingencias.Count(c => ids.Contains(c.UnidadId) && EstaAbierta(c)),
            CosechasRecientes: recientes,
            EsDemostracion: false);
    }

    // ── Aprendiz ──

    public async Task<ResumenAprendiz> ObtenerResumenAprendizAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        var hoy = DateOnly.FromDateTime(_reloj.GetLocalNow().DateTime);

        var misTareas = (await Intentar(() => tareas.ObtenerTareasAsync(cancellationToken), []))
            .Where(t => EsDe(t.Responsable, usuario) && t.Estado != EstadoTarea.Completada)
            .ToList();
        var misActividades = (await Intentar(() => actividades.ObtenerActividadesAsync(cancellationToken), []))
            .Where(a => EsDe(a.Responsable, usuario))
            .ToList();
        var misIncidencias = (await Intentar(() => fitosanitario.ObtenerContingenciasAsync(cancellationToken), []))
            .Where(c => EsDe(c.Responsable, usuario))
            .ToList();
        var listaSensores = await Intentar(() => sensores.ObtenerSensoresAsync(cancellationToken), []);

        // «Mis unidades»: donde tiene tareas, actividades o incidencias a su nombre.
        var unidades = misTareas.Select(t => t.Unidad)
            .Concat(misActividades.Select(a => a.Unidad))
            .Concat(misIncidencias.Select(c => c.Unidad))
            .Where(u => !string.IsNullOrWhiteSpace(u) && !u.Equals("Todas", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        var proximas = misTareas
            .Where(t => t.Fecha >= hoy)
            .OrderBy(t => t.Fecha).ThenBy(t => t.Hora)
            .Take(MaxTareas)
            .Select(t => new TareaProgramada(t.Titulo, t.Unidad, t.Fecha, t.Hora, t.Prioridad switch
            {
                PrioridadTareaCalendario.Alta => PrioridadTarea.Alta,
                PrioridadTareaCalendario.Baja => PrioridadTarea.Baja,
                _ => PrioridadTarea.Media,
            }))
            .ToList();

        var alertas = listaSensores
            .Where(s => s.Activo && s.Estado != EstadoLectura.EnRango)
            .Select(s => new AlertaDashboard(s.Nombre, s.Tipo, s.Valor, s.Medida, s.Unidad, EstadoDe(s)))
            .OrderBy(a => a.Estado == EstadoDashboard.Critico ? 0 : a.Estado == EstadoDashboard.Advertencia ? 1 : 2)
            .ToList();

        return new ResumenAprendiz(
            TareasPendientes: misTareas.Count,
            Unidades: unidades,
            IncidenciasRegistradas: misIncidencias.Count,
            TareasDeHoy: proximas,
            AlertasSensores: alertas,
            EsDemostracion: false);
    }

    // ── Utilidades ──

    private static bool EsMia(UnidadProductiva unidad, Usuario usuario) =>
        (unidad.ResponsableId is not null && unidad.ResponsableId == usuario.Id) || EsDe(unidad.Responsable, usuario);

    private static bool EsDe(string? responsable, Usuario usuario) =>
        !string.IsNullOrWhiteSpace(responsable) && !string.IsNullOrWhiteSpace(usuario.NombreCompleto)
        && string.Equals(responsable.Trim(), usuario.NombreCompleto, StringComparison.OrdinalIgnoreCase);

    private static bool EstaAbierta(Contingencia c) => c.Estado is EstadoContingencia.Activa or EstadoContingencia.EnSeguimiento;

    private static string Numero(double valor) => valor.ToString("#,0.##", Co);

    /// <summary>Sin permiso o sin datos para una parte: queda vacía. Sin conexión con el servidor: se informa.</summary>
    private static async Task<IReadOnlyList<T>> Intentar<T>(Func<Task<IReadOnlyList<T>>> consulta, IReadOnlyList<T> vacio)
    {
        try
        {
            return await consulta();
        }
        catch (ServicioDatosException ex) when (!ex.EsTransitorio)
        {
            return vacio;
        }
    }
}
