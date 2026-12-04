using Agrosoft.Core.Sensors;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Sensors.ViewModels;

/// <summary>Fila de "Lecturas recientes".</summary>
public sealed record FilaLectura(LecturaSensor Lectura, string Medida, bool FueraDeRango, bool Ultima)
{
    public string Fecha => TextosSensores.FechaHora(Lectura.Fecha);

    public string Valor => TextosSensores.Numero(Lectura.Valor);
}

/// <summary>
/// Detalle de sensor (SensorDetail): estado de conexión, histórico de 24 h con la franja del rango óptimo, lecturas
/// recientes filtrables por fecha y último valor. "Editar sensor", "Conectar/Desconectar" y "Eliminar": solo el administrador.
/// </summary>
public sealed partial class DetalleSensorViewModel : ViewModelBase
{
    private readonly Func<Sensor, Task> _editar;
    private readonly Func<Sensor, Task> _alternarConexion;
    private readonly Func<Sensor, Task> _eliminar;
    private IReadOnlyList<LecturaSensor> _lecturas = [];

    public DetalleSensorViewModel(
        Sensor sensor, bool puedeGestionar, int tiempoVidaMinutos, Func<Sensor, Task> editar, Func<Sensor, Task> alternarConexion, Func<Sensor, Task> eliminar)
    {
        Sensor = sensor;
        PuedeGestionar = puedeGestionar;
        TiempoVida = $"{tiempoVidaMinutos} min";
        _editar = editar;
        _alternarConexion = alternarConexion;
        _eliminar = eliminar;
    }

    public Sensor Sensor { get; }

    public bool PuedeGestionar { get; }

    public string TiempoVida { get; }

    public bool Conectado => Sensor.Estado != EstadoSensor.Desconectado;

    public bool FueraDeRango => Sensor.Estado == EstadoSensor.FueraDeRango;

    public EstiloInsignia Conexion => Conectado ? new("Conectado", "#E3F3E7", "#2F6B3F") : new("Desconectado", "#EEF0EE", "#737C76");

    public string TextoConexion => Conectado ? "Desconectar" : "Conectar";

    public string Meta => $"{Sensor.Codigo} · {Sensor.Tipo} · {Sensor.Ubicacion}";

    public IReadOnlyList<string> Periodos { get; } = ["24 h", "7 días", "30 días"];

    [ObservableProperty]
    public partial string Periodo { get; set; } = "24 h";

    [ObservableProperty]
    public partial IReadOnlyList<PuntoHistorico> Historico { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinLecturas))]
    public partial IReadOnlyList<FilaLectura> Lecturas { get; private set; } = [];

    public bool SinLecturas => Lecturas.Count == 0;

    [ObservableProperty]
    public partial DateTime? Desde { get; set; }

    [ObservableProperty]
    public partial DateTime? Hasta { get; set; }

    public IReadOnlyList<KeyValuePair<string, string>> Datos =>
    [
        new("Rango óptimo", $"{TextosSensores.Numero(Sensor.Minimo)} – {TextosSensores.Numero(Sensor.Maximo)} {Sensor.Medida}"),
        new("Última medición", _lecturas.Count > 0 ? _lecturas[0].Fecha.ToString("HH:mm:ss", TextosSensores.Cultura) : "—"),
        new("Visto por última vez", Sensor.Actualizado),
        new("Tiempo de vida", TiempoVida),
        new("Protocolo", Sensor.Protocolo),
        new("Tópico", string.IsNullOrEmpty(Sensor.Topico) ? "—" : Sensor.Topico),
    ];

    partial void OnDesdeChanged(DateTime? value) => FiltrarLecturas();

    partial void OnHastaChanged(DateTime? value) => FiltrarLecturas();

    public async Task CargarAsync(ISensoresService servicio)
    {
        ArgumentNullException.ThrowIfNull(servicio);
        Historico = await servicio.ObtenerHistoricoAsync(Sensor.Id);
        _lecturas = await servicio.ObtenerLecturasRecientesAsync(Sensor.Id);
        FiltrarLecturas();
        OnPropertyChanged(nameof(Datos));
    }

    [RelayCommand]
    private void ElegirPeriodo(string? periodo)
    {
        if (periodo is not null)
        {
            Periodo = periodo;
        }
    }

    [RelayCommand]
    private Task EditarAsync() => PuedeGestionar ? _editar(Sensor) : Task.CompletedTask;

    [RelayCommand]
    private Task AlternarConexionAsync() => PuedeGestionar ? _alternarConexion(Sensor) : Task.CompletedTask;

    [RelayCommand]
    private Task EliminarAsync() => PuedeGestionar ? _eliminar(Sensor) : Task.CompletedTask;

    private void FiltrarLecturas()
    {
        var filtradas = _lecturas
            .Where(l => Desde is null || l.Fecha.Date >= Desde.Value.Date)
            .Where(l => Hasta is null || l.Fecha.Date <= Hasta.Value.Date)
            .ToList();
        Lecturas = filtradas.Select((l, i) => new FilaLectura(l, Sensor.Medida, l.Valor > Sensor.Maximo || l.Valor < Sensor.Minimo, i == 0)).ToList();
    }
}
