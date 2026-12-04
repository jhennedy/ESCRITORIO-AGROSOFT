namespace Agrosoft.Core.Dashboard;

/// <summary>Prioridad de una tarea programada.</summary>
public enum PrioridadTarea
{
    Baja,
    Media,
    Alta,
}

/// <summary>Estado de un sensor según su última lectura.</summary>
public enum EstadoSensor
{
    Normal,
    Advertencia,
    Critico,
    SinConexion,
}

/// <summary>Último valor de una variable ambiental. <see cref="Valor"/> es null si aún no hay lecturas.</summary>
public sealed record LecturaVariable(string Variable, string Unidad, double? Valor);

/// <summary>Conteo de sensores por estado de conexión.</summary>
public sealed record ConexionSensores(int EnLinea, int Desconectados, int Inactivos)
{
    public int Total => EnLinea + Desconectados + Inactivos;
}

/// <summary>Alertas de un lote: lecturas por encima del máximo y por debajo del mínimo.</summary>
public sealed record AlertasLote(string Lote, int SobreMaximo, int BajoMinimo)
{
    public int Total => SobreMaximo + BajoMinimo;
}

/// <summary>Fila del registro de mediciones de sensores.</summary>
public sealed record MedicionSensor(
    string Sensor,
    string Variable,
    string Medicion,
    string Limite,
    DateOnly Fecha,
    TimeOnly Hora,
    EstadoSensor Estado);

/// <summary>
/// Fila de «Lecturas en tiempo real»: el sensor que representa la variable, su valor actual, el mínimo y el máximo de las
/// últimas 24 horas, su rango óptimo, cuántas de esas lecturas salieron del rango y las lecturas más recientes
/// (de la más antigua a la más nueva) para la gráfica.
/// </summary>
public sealed record LecturasVariable(
    string Variable,
    string Sensor,
    string Unidad,
    double Actual,
    double Minimo,
    double Maximo,
    double RangoMinimo,
    double RangoMaximo,
    int FueraDeUmbral,
    int Lecturas,
    IReadOnlyList<Agrosoft.Core.Sensors.LecturaSensor>? Recientes = null);

/// <summary>Panel de sensores del administrador (SensorDashboard del prototipo).</summary>
/// <param name="EsDemostracion">True cuando los datos no provienen de una fuente en vivo.</param>
public sealed record ResumenSensores(
    IReadOnlyList<LecturaVariable> Variables,
    ConexionSensores Conexion,
    IReadOnlyList<AlertasLote> AlertasPorLote,
    IReadOnlyList<MedicionSensor> Mediciones,
    bool EsDemostracion,
    DateTimeOffset? UltimaLectura = null,
    IReadOnlyList<LecturasVariable>? Lecturas24h = null);

/// <summary>Cosecha registrada recientemente.</summary>
public sealed record CosechaReciente(string Cultivo, string Unidad, DateOnly Fecha, decimal Cantidad, string UnidadMedida);

/// <summary>Dashboard del encargado técnico.</summary>
public sealed record ResumenTecnico(
    int Unidades,
    int Actividades,
    int Incidencias,
    IReadOnlyList<CosechaReciente> CosechasRecientes,
    bool EsDemostracion);

/// <summary>Tarea programada para el usuario.</summary>
public sealed record TareaProgramada(string Titulo, string Unidad, DateOnly Fecha, TimeOnly Hora, PrioridadTarea Prioridad);

/// <summary>Sensor cuya última lectura no es normal.</summary>
public sealed record AlertaSensor(string Nombre, string Tipo, double Valor, string UnidadMedida, string Unidad, EstadoSensor Estado);

/// <summary>Dashboard del aprendiz.</summary>
public sealed record ResumenAprendiz(
    int TareasPendientes,
    int Unidades,
    int IncidenciasRegistradas,
    IReadOnlyList<TareaProgramada> TareasDeHoy,
    IReadOnlyList<AlertaSensor> AlertasSensores,
    bool EsDemostracion);
