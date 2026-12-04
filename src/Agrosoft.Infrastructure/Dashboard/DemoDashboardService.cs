using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Dashboard;

/// <summary>
/// Datos de DEMOSTRACIÓN del Dashboard, tomados del prototipo de Figma Make (mock.ts y SensorDashboard.tsx).
/// </summary>
/// <remarks>
/// El backend todavía no expone un resumen para el Dashboard; cuando exista, se reemplazará por una
/// implementación que consulte la API. Todos los resúmenes se marcan con EsDemostracion = true para
/// que la interfaz lo indique.
/// </remarks>
public sealed class DemoDashboardService : IDashboardService
{
    private static readonly ResumenSensores Sensores = new(
        Variables:
        [
            new("Temperatura", "°C", null),
            new("Humedad aire", "%", null),
            new("Humedad suelo", "%", null),
            new("Luz", "lux", null),
        ],
        Conexion: new ConexionSensores(EnLinea: 6, Desconectados: 2, Inactivos: 2),
        AlertasPorLote:
        [
            new("Lote 1A", SobreMaximo: 2, BajoMinimo: 1),
            new("Lote 2A", SobreMaximo: 1, BajoMinimo: 3),
            new("Lote 5C", SobreMaximo: 2, BajoMinimo: 2),
            new("Invernadero A", SobreMaximo: 3, BajoMinimo: 1),
            new("Parcela 3", SobreMaximo: 1, BajoMinimo: 2),
        ],
        Mediciones: [],
        EsDemostracion: true);

    private static readonly ResumenTecnico Tecnico = new(
        Unidades: 4,
        Actividades: 7,
        Incidencias: 6,
        CosechasRecientes:
        [
            new("Tomate Cherry", "Cultivo de Tomate Norte", new DateOnly(2026, 7, 25), 350, "kg"),
            new("Pepino", "Invernadero Principal", new DateOnly(2026, 7, 28), 480, "kg"),
            new("Lechuga Romana", "Cultivo de Lechuga Sur", new DateOnly(2026, 8, 2), 620, "unidades"),
            new("Plántulas Tomate", "Vivero Agrosoft", new DateOnly(2026, 8, 5), 1800, "unidades"),
        ],
        EsDemostracion: true);

    private static readonly ResumenAprendiz Aprendiz = new(
        TareasPendientes: 2,
        Unidades: 2,
        IncidenciasRegistradas: 2,
        TareasDeHoy:
        [
            new("Aplicar tratamiento fungicida", "Invernadero Principal", new DateOnly(2026, 8, 10), new TimeOnly(7, 0), PrioridadTarea.Alta),
            new("Monitoreo semanal de plagas", "Todas", new DateOnly(2026, 8, 10), new TimeOnly(8, 0), PrioridadTarea.Media),
            new("Calibración de sensores", "Cultivo de Lechuga Sur", new DateOnly(2026, 8, 12), new TimeOnly(9, 0), PrioridadTarea.Media),
            new("Cosecha de tomate cherry", "Cultivo de Tomate Norte", new DateOnly(2026, 8, 15), new TimeOnly(6, 0), PrioridadTarea.Alta),
        ],
        AlertasSensores:
        [
            new("Sensor Humedad Suelo 01", "Humedad del Suelo", 38, "%", "Cultivo de Tomate Norte", EstadoSensor.Advertencia),
            new("Sensor pH 01", "pH", 7.8, "pH", "Cultivo de Lechuga Sur", EstadoSensor.Critico),
            new("Sensor Conductividad 01", "Conductividad", 3.8, "mS/cm", "Cultivo de Lechuga Sur", EstadoSensor.Critico),
            new("Sensor Lluvia 01", "Pluviometría", 0, "mm/h", "Parcela Experimental", EstadoSensor.SinConexion),
        ],
        EsDemostracion: true);

    public Task<ResumenSensores> ObtenerResumenSensoresAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Sensores);

    public Task<ResumenTecnico> ObtenerResumenTecnicoAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        Task.FromResult(Tecnico);

    public Task<ResumenAprendiz> ObtenerResumenAprendizAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        Task.FromResult(Aprendiz);
}
