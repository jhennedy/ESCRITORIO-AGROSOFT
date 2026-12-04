using Agrosoft.Core.Sensors;

namespace Agrosoft.Infrastructure.Sensors;

/// <summary>
/// Sensores SIMULADOS en memoria con INITIAL_SENSORS, SENSOR_ALERTS, INITIAL_REGISTERED_SENSORS, INITIAL_SENSOR_TYPES,
/// HISTORY_DATA y RECENT_READINGS de Sensores.tsx. Se reemplazará por la API de IoT (broker MQTT local).
/// </summary>
public sealed class DemoSensoresService : ISensoresService
{
    private const string Invernadero = "Invernadero 4.0 (broker local)";
    private const string RedGeneral = "Red general Agrosoft";

    private readonly Lock _candado = new();

    private readonly List<Sensor> _sensores =
    [
        new("temp-greenhouse", "Temperatura invernadero", "TMP-INV-001", "Hortalizas · Lote 3 · Tomate", "Hortalizas", "Lote 3", "Temperatura",
            31.6, "°C", 20, 30, EstadoSensor.FueraDeRango, "Hace 8 s", [27, 27.5, 28.2, 28.8, 29.4, 29.1, 30.2, 31.6],
            "MQTT", "agrosoft/invernadero/temp", string.Empty, Invernadero, true, "Sin sublote", "Tomate"),
        new("humidity-greenhouse", "Humedad relativa invernadero", "HRA-INV-002", "Hortalizas · Lote 3 · Tomate", "Hortalizas", "Lote 3", "Humedad relativa",
            75, "%", 60, 80, EstadoSensor.EnRango, "Hace 11 s", [72, 73, 72, 74, 76, 75, 74, 75],
            "MQTT", "agrosoft/invernadero/humedad", string.Empty, Invernadero, true, "Sin sublote", "Tomate"),
        new("soil-3a", "Humedad del suelo 3A", "HDS-3A-003", "Hortalizas · Lote 3 · Sublote 3A", "Hortalizas", "Lote 3", "Humedad del suelo",
            32, "%", 35, 55, EstadoSensor.FueraDeRango, "Hace 14 s", [43, 41, 40, 38, 37, 35, 34, 32],
            "MQTT", "agrosoft/lote3/suelo-3a", string.Empty, Invernadero, true, "Sublote 3A", "Tomate"),
        new("light-greenhouse", "Luminosidad invernadero", "LUX-INV-004", "Hortalizas · Lote 3 · Invernadero", "Hortalizas", "Lote 3", "Luminosidad",
            25629, "lux", 10000, 40000, EstadoSensor.EnRango, "Hace 17 s", [18000, 20500, 22000, 24800, 26300, 25900, 25400, 25629],
            "MQTT", "agrosoft/invernadero/luz", string.Empty, Invernadero, true, "Sin sublote", "Tomate"),
        new("temp-pancoger", "Temperatura Pancoger", "TMP-PAN-005", "Pancoger · Lote 1 · Fríjol", "Pancoger", "Lote 1", "Temperatura",
            24.6, "°C", 18, 30, EstadoSensor.EnRango, "Hace 22 s", [22.8, 23.2, 23.7, 24.1, 24, 24.5, 24.7, 24.6],
            "MQTT", "agrosoft/pancoger/temp", string.Empty, RedGeneral, true, "Sublote 1A", "Fríjol", "1", "lot-1", "sub-1a", "crop-1"),
        new("soil-1b", "Humedad del suelo 1B", "HDS-1B-006", "Pancoger · Lote 1 · Sublote 1B", "Pancoger", "Lote 1", "Humedad del suelo",
            41, "%", 35, 55, EstadoSensor.Desconectado, "Visto hace 47 min (TTL 15 min)", [41, 41, 41, 41, 41, 41, 41, 41],
            "HTTP", string.Empty, "http://192.168.1.50/lectura", RedGeneral, true, "Sublote 1B", "Maíz", "1", "lot-1", "sub-1b", "crop-2"),
    ];

    private static readonly IReadOnlyList<AlertaSensor> Alertas =
    [
        new(new DateTime(2026, 11, 8, 19, 13, 5), "Temperatura invernadero", "Lote 3", "—", "30,2 °C", "30 °C", "Exceso", "Laura Gómez", true),
        new(new DateTime(2026, 11, 8, 18, 57, 40), "Humedad del suelo 3A", "Lote 3", "Sublote 3A", "32 %", "35 %", "Déficit", "Laura Gómez", true),
        new(new DateTime(2026, 11, 8, 13, 40, 12), "Temperatura invernadero", "Lote 3", "—", "31,8 °C", "30 °C", "Exceso", "Laura Gómez", false),
        new(new DateTime(2026, 11, 8, 5, 22, 47), "Temperatura invernadero", "Lote 3", "—", "19,4 °C", "20 °C", "Déficit", "Laura Gómez", false),
        new(new DateTime(2026, 11, 7, 14, 5, 31), "Humedad relativa invernadero", "Lote 3", "—", "84 %", "80 %", "Exceso", "Laura Gómez", false),
        new(new DateTime(2026, 11, 6, 12, 48, 10), "Temperatura Pancoger", "Lote 1", "Sublote 1B", "30,6 °C", "30 °C", "Exceso", "Andrés Ruiz", false),
    ];

    private readonly List<SensorRegistrado> _registrados =
    [
        new("registered-1", "Temperatura invernadero", "TMP-INV-001", "Temperatura", "Hortalizas", "Lote 3", "Sin sublote", "Tomate", "Lote 3 · Tomate",
            "MQTT", "agrosoft/invernadero/temp", string.Empty, Invernadero, 20, 30, "°C", true),
        new("registered-2", "Humedad del suelo 3A", "HDS-3A-003", "Humedad del suelo", "Hortalizas", "Lote 3", "Sublote 3A", "Tomate", "Lote 3 · 3A",
            "MQTT", "agrosoft/lote3/suelo-3a", string.Empty, Invernadero, 35, 55, "%", true),
        new("registered-3", "Humedad del suelo 1B", "HDS-1B-006", "Humedad del suelo", "Pancoger", "Lote 1", "Sublote 1B", "Fríjol", "Lote 1 · 1B",
            "HTTP", string.Empty, "http://192.168.1.50/lectura", RedGeneral, 35, 55, "%", true),
    ];

    private readonly List<TipoSensor> _tipos =
    [
        new("type-temperature", "Temperatura", "°C", 1, 10, "Temperatura del aire"),
        new("type-relative-humidity", "Humedad relativa", "%", 0, 10, "Humedad del aire"),
        new("type-soil-humidity", "Humedad del suelo", "%", 0, 15, "Contenido volumétrico de agua en el suelo"),
        new("type-light", "Luminosidad", "lux", 0, 10, "Intensidad de luz"),
    ];

    private ConexionSensores _conexion = new(
        string.Empty, "MQTT", string.Empty, 1883, "agrosoft/invernadero/", "Lote 3 (Hortalizas)", "Sin sublote",
        "temp\nhumedad\nsuelo\nluz", string.Empty, string.Empty, false, true, true);

    /// <summary>HISTORY_DATA: lecturas de la temperatura del invernadero cada 3 horas.</summary>
    private static readonly IReadOnlyList<PuntoHistorico> HistoricoTemperatura =
    [
        new("00:00", 23.8), new("03:00", 22.4), new("06:00", 19.4), new("09:00", 24.8), new("12:00", 28.7),
        new("15:00", 31.8), new("18:00", 29.6), new("21:00", 30.9), new("24:00", 27.2),
    ];

    /// <summary>RECENT_READINGS de la temperatura del invernadero.</summary>
    private static readonly IReadOnlyList<LecturaSensor> RecientesTemperatura =
    [
        new(new DateTime(2026, 11, 8, 19, 14, 5), 30.9), new(new DateTime(2026, 11, 8, 19, 13, 35), 30.7),
        new(new DateTime(2026, 11, 8, 19, 13, 5), 30.2), new(new DateTime(2026, 11, 8, 19, 12, 35), 29.8),
        new(new DateTime(2026, 11, 8, 19, 12, 5), 29.6),
    ];

    public Task<IReadOnlyList<Sensor>> ObtenerSensoresAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            // «Última lectura: 08:05:52 a. m.» de Figma.
            return Task.FromResult<IReadOnlyList<Sensor>>(_sensores.Select(s => s with { UltimaLectura = s.UltimaLectura ?? HoyA(8, 5, 52) }).ToList());
        }
    }

    private static DateTimeOffset HoyA(int hora, int minuto, int segundo) => new(DateTime.Today.Add(new TimeSpan(hora, minuto, segundo)));

    public Task<Sensor> GuardarSensorAsync(Sensor sensor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        lock (_candado)
        {
            var indice = _sensores.FindIndex(s => s.Id == sensor.Id);
            if (indice >= 0)
            {
                _sensores[indice] = sensor;
                return Task.FromResult(sensor);
            }

            if (string.IsNullOrEmpty(sensor.Id))
            {
                sensor = sensor with { Id = $"created-{Guid.NewGuid():N}"[..16] };
            }

            _sensores.Add(sensor);
            return Task.FromResult(sensor);
        }
    }

    public Task EliminarSensorAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var sensor = _sensores.FirstOrDefault(s => s.Id == id);
            _sensores.RemoveAll(s => s.Id == id);
            if (sensor is not null)
            {
                _registrados.RemoveAll(r => r.Codigo == sensor.Codigo);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PuntoHistorico>> ObtenerHistoricoAsync(string sensorId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            if (sensorId == "temp-greenhouse")
            {
                return Task.FromResult(HistoricoTemperatura);
            }

            // Para los demás sensores, las 8 últimas lecturas y el valor actual repartidos en 24 horas.
            var sensor = _sensores.FirstOrDefault(s => s.Id == sensorId);
            if (sensor is null)
            {
                return Task.FromResult<IReadOnlyList<PuntoHistorico>>([]);
            }

            var valores = sensor.Lecturas.Append(sensor.Valor).ToList();
            return Task.FromResult<IReadOnlyList<PuntoHistorico>>(valores
                .Select((v, i) => new PuntoHistorico($"{i * 3:00}:00", v))
                .ToList());
        }
    }

    public Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasDelDiaAsync(string sensorId, CancellationToken cancellationToken = default) =>
        ObtenerLecturasRecientesAsync(sensorId, cancellationToken);

    public Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasRecientesAsync(string sensorId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            if (sensorId == "temp-greenhouse")
            {
                return Task.FromResult(RecientesTemperatura);
            }

            var sensor = _sensores.FirstOrDefault(s => s.Id == sensorId);
            if (sensor is null)
            {
                return Task.FromResult<IReadOnlyList<LecturaSensor>>([]);
            }

            var ultima = new DateTime(2026, 11, 8, 19, 14, 5);
            return Task.FromResult<IReadOnlyList<LecturaSensor>>(sensor.Lecturas.Reverse().Take(5)
                .Select((v, i) => new LecturaSensor(ultima.AddSeconds(-30 * i), v))
                .ToList());
        }
    }

    public Task<IReadOnlyList<AlertaSensor>> ObtenerAlertasAsync(CancellationToken cancellationToken = default) => Task.FromResult(Alertas);

    public Task<IReadOnlyList<SensorRegistrado>> ObtenerRegistradosAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<SensorRegistrado>>(_registrados.ToList());
        }
    }

    public Task<SensorRegistrado> GuardarRegistradoAsync(SensorRegistrado sensor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        lock (_candado)
        {
            var indice = _registrados.FindIndex(r => r.Id == sensor.Id || (!string.IsNullOrEmpty(sensor.Codigo) && r.Codigo == sensor.Codigo));
            if (indice >= 0)
            {
                sensor = sensor with { Id = _registrados[indice].Id };
                _registrados[indice] = sensor;
                return Task.FromResult(sensor);
            }

            if (string.IsNullOrEmpty(sensor.Id))
            {
                sensor = sensor with { Id = $"registered-{Guid.NewGuid():N}"[..19] };
            }

            _registrados.RemoveAll(r => r.Nombre == sensor.Nombre);
            _registrados.Insert(0, sensor);
            return Task.FromResult(sensor);
        }
    }

    public Task<IReadOnlyList<TipoSensor>> ObtenerTiposAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<TipoSensor>>(_tipos.ToList());
        }
    }

    public Task<TipoSensor> GuardarTipoAsync(TipoSensor tipo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(tipo.Id))
            {
                tipo = tipo with { Id = $"type-{Guid.NewGuid():N}"[..13] };
            }

            _tipos.RemoveAll(t => string.Equals(t.Nombre, tipo.Nombre, StringComparison.OrdinalIgnoreCase));
            _tipos.Insert(0, tipo);
            return Task.FromResult(tipo);
        }
    }

    public Task<ConexionSensores> ObtenerConexionAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult(_conexion);
        }
    }

    public Task GuardarConexionAsync(ConexionSensores conexion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        lock (_candado)
        {
            _conexion = conexion;
        }

        return Task.CompletedTask;
    }

    /// <summary>Las listas fijas de los formularios del prototipo.</summary>
    public Task<OpcionesSensores> ObtenerOpcionesAsync(CancellationToken cancellationToken = default) => Task.FromResult(new OpcionesSensores(
        ["Temperatura (°C)", "Humedad del suelo (%)", "Humedad relativa (%)", "Luminosidad (lux)"],
        [Invernadero, RedGeneral],
        ["Hortalizas", "Pancoger"],
        ["Lote 3 (Hortalizas)", "Lote 1 (Pancoger)"],
        ["Sin sublote", "Sublote 3A", "Sublote 1B"],
        ["Tomate", "Fríjol", "Pepino"]));

    public Task<PruebaConexion> ProbarConexionAsync(string servidor, int puerto, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PruebaConexion(true, "Conexión correcta"));

    /// <summary>Valores del panel «Estado del broker» de Figma.</summary>
    public Task<EstadoBroker> ObtenerEstadoBrokerAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new EstadoBroker(true, "Local (sin internet)", 5, 6, 12, HoyA(19, 14, 5)));

    /// <summary>El mensaje de ejemplo de Figma.</summary>
    public Task<MensajeEscuchado> EscucharTopicoAsync(string topico, CancellationToken cancellationToken = default) =>
        Task.FromResult(new MensajeEscuchado(true, topico, "{\"valor\": 30.0, \"unidad\": \"°C\"}", HoyA(19, 14, 5), string.Empty));
}
