using System.Globalization;
using System.Text.RegularExpressions;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Sensors.ViewModels;

/// <summary>Fila de "Sensores registrados".</summary>
public sealed record FilaSensorRegistrado(SensorRegistrado Registro)
{
    public string Nombre => Registro.Nombre;

    public string Tipo => Registro.Tipo;

    public string Ubicacion => Registro.Ubicacion;

    public string Protocolo => Registro.Protocolo;

    public string Rango => Registro.Rango;

    public string Estado => Registro.EstadoTexto;

    public bool Activo => Registro.Activo;
}

/// <summary>
/// Registrar / Editar sensor (RegisterSensorScreen): datos del sensor, ubicación y rango óptimo con su barra,
/// "Probar conexión" (escuchar el tópico) y la tabla "Sensores registrados", cuyos registros se cargan en el formulario.
/// Con un cultivo activo, unidad, lote, sublote y cultivo quedan bloqueados.
/// </summary>
public sealed partial class RegistroSensorViewModel : ViewModelBase
{
    private readonly Sensor? _sensor;
    private readonly ContextoCultivo? _cultivo;
    private readonly Func<SensorRegistrado, Sensor?, Task> _alGuardar;
    private readonly Action _alCancelar;
    private string? _editandoId;

    public RegistroSensorViewModel(
        Sensor? sensor, ContextoCultivo? cultivo, IReadOnlyList<SensorRegistrado> registrados, Func<SensorRegistrado, Sensor?, Task> alGuardar, Action alCancelar,
        OpcionesSensores? opciones = null)
    {
        ArgumentNullException.ThrowIfNull(registrados);
        if (opciones is not null)
        {
            Tipos = opciones.Tipos;
            Configuraciones = opciones.Configuraciones;
            Unidades = opciones.Unidades;
            Lotes = opciones.Lotes;
            Sublotes = opciones.Sublotes;
            Cultivos = opciones.Cultivos;
        }

        _sensor = sensor;
        _cultivo = cultivo;
        _alGuardar = alGuardar;
        _alCancelar = alCancelar;
        Registrados = registrados.Select(r => new FilaSensorRegistrado(r)).ToList();
        if (sensor is not null)
        {
            Nombre = sensor.Nombre;
            Codigo = sensor.Codigo;
            Tipo = $"{sensor.Tipo} ({sensor.Medida})";
            Protocolo = sensor.Protocolo;
            Topico = sensor.Topico;
            Url = sensor.Url;
            Configuracion = sensor.Configuracion;
            Activo = sensor.Activo;
            UnidadProductiva = sensor.Unidad;
            Lote = $"{sensor.Lote} ({sensor.Unidad})";
            Sublote = sensor.Sublote;
            CultivoNombre = sensor.Cultivo;
            Minimo = Texto(sensor.Minimo);
            Maximo = Texto(sensor.Maximo);
            _editandoId = sensor.Id;
        }
        else
        {
            UnidadProductiva = cultivo?.UnidadNombre ?? "Hortalizas";
            Lote = cultivo is null ? "Lote 3 (Hortalizas)" : $"{cultivo.LoteNombre} ({cultivo.UnidadNombre})";
            Sublote = cultivo is null ? "Sin sublote" : cultivo.SubloteNombre ?? "Sin sublote";
            CultivoNombre = cultivo?.CultivoNombre ?? "Tomate";
        }

        // Con datos reales, los valores por defecto del prototipo se cambian por la primera opción disponible.
        if (opciones is not null)
        {
            // Sin tipos en la base no se ofrece el de ejemplo («Temperatura (°C)»): no existe y el guardado fallaría.
            Tipo = Tipos.Count == 0 ? string.Empty : Elegir(Tipo, Tipos);
            Configuracion = Elegir(Configuracion, Configuraciones);
            if (cultivo is null)
            {
                UnidadProductiva = Elegir(UnidadProductiva, Unidades);
                Lote = Elegir(Lote, Lotes);
                Sublote = Elegir(Sublote, Sublotes);
                CultivoNombre = Elegir(CultivoNombre, Cultivos);
            }
        }
    }

    /// <summary>El valor actual si está en la lista (o la lista está vacía); si no, la primera opción.</summary>
    private static string Elegir(string actual, IReadOnlyList<string> opciones) =>
        opciones.Count == 0 || opciones.Contains(actual) ? actual : opciones[0];

    public bool EsEdicion => _sensor is not null;

    /// <summary>La base aún no tiene tipos de sensor: el formulario avisa que hay que crearlos primero en la pestaña Tipos.</summary>
    public bool SinTipos => Tipos.Count == 0;

    public bool Bloqueado => _cultivo is not null;

    public string TextoGuardar => EsEdicion ? "Guardar cambios" : "Guardar sensor";

    public IReadOnlyList<string> Tipos { get; private set; } = ["Temperatura (°C)", "Humedad del suelo (%)", "Humedad relativa (%)", "Luminosidad (lux)"];

    public IReadOnlyList<string> Protocolos { get; } = ["MQTT", "HTTP"];

    public IReadOnlyList<string> Configuraciones { get; private set; } = ["Invernadero 4.0 (broker local)", "Red general Agrosoft"];

    public IReadOnlyList<string> Unidades { get; private set; } = ["Hortalizas", "Pancoger"];

    public IReadOnlyList<string> Lotes { get; private set; } = ["Lote 3 (Hortalizas)", "Lote 1 (Pancoger)"];

    public IReadOnlyList<string> Sublotes { get; private set; } = ["Sin sublote", "Sublote 3A", "Sublote 1B"];

    public IReadOnlyList<string> Cultivos { get; private set; } = ["Tomate", "Fríjol", "Pepino"];

    public IReadOnlyList<FilaSensorRegistrado> Registrados { get; }

    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Codigo { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Medida), nameof(TextoDeficit), nameof(TextoOptimo), nameof(TextoExceso))]
    public partial string Tipo { get; set; } = "Temperatura (°C)";

    [ObservableProperty]
    public partial string Protocolo { get; set; } = "MQTT";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TopicoConsola))]
    public partial string Topico { get; set; } = "agrosoft/invernadero/temp";

    [ObservableProperty]
    public partial string Url { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Configuracion { get; set; } = "Invernadero 4.0 (broker local)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoActivo))]
    public partial bool Activo { get; set; } = true;

    public string TextoActivo => Activo ? "Sí" : "No";

    [ObservableProperty]
    public partial string UnidadProductiva { get; set; }

    [ObservableProperty]
    public partial string Lote { get; set; }

    [ObservableProperty]
    public partial string Sublote { get; set; }

    [ObservableProperty]
    public partial string CultivoNombre { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDeficit), nameof(TextoOptimo))]
    public partial string Minimo { get; set; } = "20";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoExceso), nameof(TextoOptimo))]
    public partial string Maximo { get; set; } = "30";

    /// <summary>Unidad entre paréntesis del tipo: "Temperatura (°C)" → "°C".</summary>
    public string Medida => Regex.Match(Tipo, @"\(([^)]+)\)$") is { Success: true } m ? m.Groups[1].Value : string.Empty;

    private string TipoSinMedida => Regex.Replace(Tipo, @"\s*\([^)]*\)$", string.Empty);

    public string TextoDeficit => $"Déficit < {Minimo} {Medida}";

    public string TextoOptimo => $"Óptimo {Minimo} – {Maximo} {Medida}";

    public string TextoExceso => $"Exceso > {Maximo} {Medida}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEscuchar))]
    public partial bool Escuchando { get; private set; }

    public string TextoEscuchar => Escuchando ? "Escuchando tópico…" : "Escuchar tópico";

    public string TopicoConsola => string.IsNullOrEmpty(Topico) ? "agrosoft/invernadero/temp" : Topico;

    [RelayCommand]
    private void AlternarActivo() => Activo = !Activo;

    /// <summary>Escucha el tópico en el broker (lo asigna la página); null = mensaje de ejemplo de Figma.</summary>
    public Func<string, Task<MensajeEscuchado>>? Escuchador { get; set; }

    [ObservableProperty]
    public partial string MensajeConsola { get; private set; } = "{\"valor\": 30.0, \"unidad\": \"°C\"}";

    [ObservableProperty]
    public partial string TextoRecibido { get; private set; } = "Recibido 19:14:05";

    [ObservableProperty]
    public partial string AvisoEscucha { get; private set; } = "Se recibió un mensaje. El sensor quedará Conectado al guardarlo.";

    [RelayCommand]
    private async Task EscucharAsync()
    {
        Escuchando = true;
        if (Escuchador is null)
        {
            return;
        }

        try
        {
            var r = await Escuchador(Topico.Trim());
            if (r.Recibido)
            {
                var hora = r.Fecha?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";
                var topico = r.Topico.Trim();
                MensajeConsola = r.Mensaje;
                TextoRecibido = string.Equals(topico, Topico.Trim(), StringComparison.Ordinal) ? $"Recibido {hora}" : $"Recibido {hora} en {topico}";
                AvisoEscucha = "Se recibió un mensaje. El sensor quedará Conectado al guardarlo.";
            }
            else
            {
                MensajeConsola = "Sin mensajes";
                TextoRecibido = string.Empty;
                AvisoEscucha = $"{r.Motivo} Revisa el tópico y que el dispositivo esté publicando.";
            }
        }
        catch (Agrosoft.Core.Common.ServicioDatosException ex)
        {
            MensajeConsola = "Sin mensajes";
            TextoRecibido = string.Empty;
            AvisoEscucha = ex.Message;
        }
        finally
        {
            Escuchando = false;
        }
    }

    [RelayCommand]
    private void Cancelar() => _alCancelar();

    /// <summary>editSensor: carga un registro de la tabla en el formulario.</summary>
    [RelayCommand]
    private void EditarRegistrado(FilaSensorRegistrado? fila)
    {
        if (fila is null)
        {
            return;
        }

        var r = fila.Registro;
        Nombre = r.Nombre;
        Codigo = r.Codigo;
        Tipo = $"{r.Tipo} ({r.Medida})";
        Protocolo = r.Protocolo;
        Topico = r.Topico;
        Url = r.Url;
        Configuracion = r.Configuracion;
        Activo = r.Activo;
        UnidadProductiva = r.UnidadProductiva;
        Lote = $"{r.Lote} ({r.UnidadProductiva})";
        Sublote = r.Sublote;
        CultivoNombre = r.Cultivo;
        Minimo = Texto(r.Minimo);
        Maximo = Texto(r.Maximo);
        _editandoId = r.Id;
    }

    /// <summary>saveSensor: el nombre y el código vacíos toman valores por defecto, como en el prototipo.</summary>
    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (string.IsNullOrWhiteSpace(Tipo))
        {
            return;  // el aviso «Aún no hay tipos de sensor» ya se muestra bajo el campo
        }

        var unidad = _cultivo?.UnidadNombre ?? UnidadProductiva;
        var lote = _cultivo?.LoteNombre ?? Lote.Split(" (")[0];
        var sublote = _cultivo is null ? Sublote : _cultivo.SubloteNombre ?? "Sin sublote";
        var cultivo = _cultivo?.CultivoNombre ?? CultivoNombre;
        var nombre = string.IsNullOrWhiteSpace(Nombre) ? "Nuevo sensor" : Nombre.Trim();
        var codigo = string.IsNullOrWhiteSpace(Codigo)
            ? $"SEN-{DateTime.Now.Ticks % 10000:0000}"
            : Codigo.Trim();
        var registro = new SensorRegistrado(
            EsEdicion ? string.Empty : _editandoId ?? string.Empty, nombre, codigo, TipoSinMedida, unidad, lote, sublote, cultivo,
            $"{lote} · {(sublote == "Sin sublote" ? cultivo : sublote.Replace("Sublote ", string.Empty, StringComparison.Ordinal))}",
            Protocolo, Topico.Trim(), Url.Trim(), Configuracion, TextosSensores.LeerNumero(Minimo), TextosSensores.LeerNumero(Maximo), Medida, Activo);
        await _alGuardar(registro, _sensor);
    }

    private static string Texto(double valor) => valor.ToString("0.##", CultureInfo.InvariantCulture);
}
