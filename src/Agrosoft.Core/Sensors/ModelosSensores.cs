using System.Globalization;

namespace Agrosoft.Core.Sensors;

/// <summary>Estado de la lectura de un sensor (SensorStatus de Sensores.tsx).</summary>
public enum EstadoSensor
{
    EnRango,
    FueraDeRango,
    Desconectado,
}

/// <summary>Sensor con su última lectura (LiveSensor de Sensores.tsx).</summary>
public sealed record Sensor(
    string Id,
    string Nombre,
    string Codigo,
    string Ubicacion,
    string Unidad,
    string Lote,
    string Tipo,
    double Valor,
    string Medida,
    double Minimo,
    double Maximo,
    EstadoSensor Estado,
    string Actualizado,
    IReadOnlyList<double> Lecturas,
    string Protocolo,
    string Topico,
    string Url,
    string Configuracion,
    bool Activo,
    string Sublote,
    string Cultivo,
    string? UnidadId = null,
    string? LoteId = null,
    string? SubloteId = null,
    string? CultivoId = null,
    DateTimeOffset? UltimaLectura = null)
{
    /// <summary>Valor con formato es-CO: hasta un decimal ("31,6", "25.629").</summary>
    public string ValorTexto => Valor.ToString("#,0.#", CultureInfo.GetCultureInfo("es-CO"));

    /// <summary>Exceso, Déficit, Normal o Sin datos.</summary>
    public string Condicion => Estado == EstadoSensor.Desconectado ? "Sin datos" : CondicionDe(Valor, Minimo, Maximo);

    public static string CondicionDe(double valor, double minimo, double maximo) =>
        valor > maximo ? "Exceso" : valor < minimo ? "Déficit" : "Normal";

    /// <summary>Estado según el valor y el rango: desconectado si no está activo, fuera de rango si sale del rango.</summary>
    public static EstadoSensor EvaluarEstado(double valor, double minimo, double maximo, bool activo) =>
        !activo ? EstadoSensor.Desconectado
        : valor < minimo || valor > maximo ? EstadoSensor.FueraDeRango
        : EstadoSensor.EnRango;
}

/// <summary>Punto del histórico de lecturas.</summary>
public sealed record PuntoHistorico(string Hora, double Valor);

/// <summary>Lectura reciente de un sensor.</summary>
public sealed record LecturaSensor(DateTime Fecha, double Valor);

/// <summary>Alerta generada cuando una lectura sale del rango (SensorAlert).</summary>
public sealed record AlertaSensor(
    DateTime Fecha, string Sensor, string Lote, string Sublote, string Medido, string Umbral, string Tipo, string NotificadoA, bool Activa);

/// <summary>Registro de "Sensores registrados" en la pantalla de registro (RegisteredSensor).</summary>
public sealed record SensorRegistrado(
    string Id,
    string Nombre,
    string Codigo,
    string Tipo,
    string UnidadProductiva,
    string Lote,
    string Sublote,
    string Cultivo,
    string Ubicacion,
    string Protocolo,
    string Topico,
    string Url,
    string Configuracion,
    double Minimo,
    double Maximo,
    string Medida,
    bool Activo)
{
    public string Rango => string.Create(CultureInfo.GetCultureInfo("es-CO"), $"{Minimo} - {Maximo} {Medida}");

    public string EstadoTexto => Activo ? "Activo" : "Inactivo";
}

/// <summary>Tipo de sensor con su unidad, decimales y tiempo de vida de la lectura.</summary>
public sealed record TipoSensor(string Id, string Nombre, string Medida, int Decimales, int TiempoVidaMinutos, string Descripcion, string? Imagen = null);

/// <summary>Conexión global con el broker (ConnectionScreen).</summary>
public sealed record ConexionSensores(
    string Nombre,
    string Protocolo,
    string Servidor,
    int Puerto,
    string Prefijo,
    string Lote,
    string Sublote,
    string TopicosDefecto,
    string TopicosPersonalizados,
    string Usuario,
    bool TieneContrasena,
    bool Activa,
    bool Descubrimiento,
    string? NuevaContrasena = null);

/// <summary>
/// Opciones de los formularios de registro y de conexión: tipos ("Temperatura (°C)"), configuraciones de conexión,
/// unidades, lotes ("Lote 3 (Hortalizas)"), sublotes (con "Sin sublote") y cultivos.
/// </summary>
public sealed record OpcionesSensores(
    IReadOnlyList<string> Tipos,
    IReadOnlyList<string> Configuraciones,
    IReadOnlyList<string> Unidades,
    IReadOnlyList<string> Lotes,
    IReadOnlyList<string> Sublotes,
    IReadOnlyList<string> Cultivos);

/// <summary>Resultado de «Probar conexión» con el broker.</summary>
public sealed record PruebaConexion(bool Correcta, string Mensaje);

/// <summary>Panel «Estado del broker»: lo que sabe el servidor de su conexión con el broker.</summary>
public sealed record EstadoBroker(
    bool Conectado, string Red, int SensoresEscuchando, int SensoresTotal, int MensajesUltimoMinuto, DateTimeOffset? UltimoMensaje);

/// <summary>Resultado de «Escuchar tópico»: el mensaje recibido o el motivo por el que no llegó.</summary>
public sealed record MensajeEscuchado(bool Recibido, string Topico, string Mensaje, DateTimeOffset? Fecha, string Motivo);

/// <summary>Sensores IoT: monitoreo, alertas, tipos y conexión.</summary>
public interface ISensoresService
{
    Task<IReadOnlyList<Sensor>> ObtenerSensoresAsync(CancellationToken cancellationToken = default);

    Task<Sensor> GuardarSensorAsync(Sensor sensor, CancellationToken cancellationToken = default);

    Task EliminarSensorAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Histórico de las últimas 24 horas (cada 3 horas).</summary>
    Task<IReadOnlyList<PuntoHistorico>> ObtenerHistoricoAsync(string sensorId, CancellationToken cancellationToken = default);

    /// <summary>Lecturas recientes, de la más nueva a la más antigua.</summary>
    Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasRecientesAsync(string sensorId, CancellationToken cancellationToken = default);

    /// <summary>Todas las lecturas de las últimas 24 horas, de la más nueva a la más antigua.</summary>
    Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasDelDiaAsync(string sensorId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AlertaSensor>> ObtenerAlertasAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SensorRegistrado>> ObtenerRegistradosAsync(CancellationToken cancellationToken = default);

    Task<SensorRegistrado> GuardarRegistradoAsync(SensorRegistrado sensor, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TipoSensor>> ObtenerTiposAsync(CancellationToken cancellationToken = default);

    Task<TipoSensor> GuardarTipoAsync(TipoSensor tipo, CancellationToken cancellationToken = default);

    Task<ConexionSensores> ObtenerConexionAsync(CancellationToken cancellationToken = default);

    Task GuardarConexionAsync(ConexionSensores conexion, CancellationToken cancellationToken = default);

    /// <summary>Opciones de las listas de los formularios.</summary>
    Task<OpcionesSensores> ObtenerOpcionesAsync(CancellationToken cancellationToken = default);

    /// <summary>Comprueba que el broker responde en esa dirección y puerto.</summary>
    Task<PruebaConexion> ProbarConexionAsync(string servidor, int puerto, CancellationToken cancellationToken = default);

    /// <summary>Estado de la conexión del servidor con el broker de la conexión principal.</summary>
    Task<EstadoBroker> ObtenerEstadoBrokerAsync(CancellationToken cancellationToken = default);

    /// <summary>Espera hasta 30 segundos un mensaje del tópico (o devuelve uno recibido hace poco).</summary>
    Task<MensajeEscuchado> EscucharTopicoAsync(string topico, CancellationToken cancellationToken = default);
}
