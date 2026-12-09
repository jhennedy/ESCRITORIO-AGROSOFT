using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Security;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Sensors.ViewModels;

/// <summary>Pestañas de Sensores IoT (Tab de Sensores.tsx).</summary>
public enum PestanaSensores
{
    Monitoreo,
    Alertas,
    Tipos,
    Conexion,
}

/// <summary>Textos y estilos compartidos de Sensores.</summary>
public static class TextosSensores
{
    public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    public static string Numero(double valor) => valor.ToString("#,0.##", Cultura);

    /// <summary>
    /// «Última lectura: 08:05:52 a. m.» (Figma) si es de hoy; si es de otro día lleva la fecha, para que una lectura
    /// vieja no parezca de ahora: «Última lectura: ayer 01:55 a. m.» o «Última lectura: 04/12/2026 01:55 a. m.».
    /// </summary>
    public static string UltimaLectura(DateTimeOffset? ultima, DateTime hoy)
    {
        if (ultima is not { } u)
        {
            return "Sin lecturas";
        }

        var local = u.ToLocalTime().DateTime;
        return local.Date == hoy.Date ? $"Última lectura: {local.ToString("hh:mm:ss tt", Cultura)}"
            : local.Date == hoy.Date.AddDays(-1) ? $"Última lectura: ayer {local.ToString("hh:mm tt", Cultura)}"
            : $"Última lectura: {local.ToString("dd/MM/yyyy hh:mm tt", Cultura)}";
    }

    public static string FechaHora(DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    public static EstiloInsignia Estado(EstadoSensor estado) => estado switch
    {
        EstadoSensor.EnRango => new("En rango", "#E3F3E7", "#2F6B3F"),
        EstadoSensor.FueraDeRango => new("Fuera de rango", "#FEE7E7", "#B92F2F"),
        _ => new("Desconectado", "#EEF0EE", "#737C76"),
    };

    public static bool EnAlcance(Sensor sensor, ContextoCultivo? cultivo) => cultivo is null || sensor.CultivoId == cultivo.CultivoId;

    public static double LeerNumero(string? texto) =>
        double.TryParse((texto ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) ? valor : 0;
}

/// <summary>Tarjeta de sensor del monitoreo (SensorCard).</summary>
public sealed record TarjetaSensor(Sensor Sensor)
{
    public string Nombre => Sensor.Nombre;

    public string Codigo => $"{Sensor.Codigo} · {Sensor.Ubicacion}";

    public string Valor => Sensor.ValorTexto;

    public string Medida => Sensor.Medida;

    public string Actualizado => Sensor.Actualizado;

    public bool Desconectado => Sensor.Estado == EstadoSensor.Desconectado;

    public EstiloInsignia Estado => TextosSensores.Estado(Sensor.Estado);
}

/// <summary>Aviso rojo de sensor fuera de rango (AlertCard).</summary>
public sealed record AvisoSensor(string Titulo, string Texto);

/// <summary>Fila de la tabla de alertas.</summary>
public sealed record FilaAlertaSensor(AlertaSensor Alerta)
{
    public string Fecha => TextosSensores.FechaHora(Alerta.Fecha);

    public string Sensor => Alerta.Sensor;

    public string Lote => Alerta.Lote;

    public string Sublote => Alerta.Sublote;

    public string Medido => Alerta.Medido;

    public string Umbral => Alerta.Umbral;

    public string Notificado => Alerta.NotificadoA;

    public bool Activa => Alerta.Activa;

    public bool EsExceso => Alerta.Tipo == "Exceso";

    public EstiloInsignia Tipo => EsExceso ? new("Exceso", "#FEE7E7", "#B92F2F") : new("Déficit", "#E7F0F5", "#365F78");
}

/// <summary>Fila de "Tipos registrados".</summary>
public sealed record FilaTipoSensor(TipoSensor Tipo)
{
    public string Nombre => Tipo.Nombre;

    public string Medida => Tipo.Medida;

    public string Decimales => Tipo.Decimales.ToString(CultureInfo.InvariantCulture);

    public string TiempoVida => $"{Tipo.TiempoVidaMinutos} min";

    public string Descripcion => Tipo.Descripcion;
}

/// <summary>
/// Sensores IoT (Sensores.tsx): pestañas Monitoreo en tiempo real, Alertas, Tipos de sensor y Conexión (esta última solo
/// para el administrador). El registro y el detalle de un sensor se muestran como pantallas internas: "Volver" las cierra.
/// Registrar, editar, conectar y eliminar sensores, ver los tipos registrados y guardar la conexión: solo el administrador.
/// </summary>
public sealed partial class SensoresViewModel : PageViewModel, IDisposable, IVolverInterno
{
    public const string Todos = "all";

    private readonly ISensoresService _servicio;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private readonly ISelectorArchivos _selector;
    private IReadOnlyList<Sensor> _enAlcance = [];
    private IReadOnlyList<AlertaSensor> _alertas = [];

    public SensoresViewModel(
        ISensoresService servicio, ISessionService sesion, IPermissionService permisos, IDialogService dialogos, INotificador notificador,
        IContextoCultivo contexto, ISelectorArchivos selector)
        : base(PageCatalog.Obtener(PageKey.Sensores))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _dialogos = dialogos;
        _notificador = notificador;
        _contexto = contexto;
        _selector = selector;
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeGestionar = rol is { } r && permisos.Puede(r, ModuloSistema.Sensores, AccionPermiso.Crear);
        VerConexion = rol == Rol.Administrador;
    }

    public bool PuedeGestionar { get; }

    /// <summary>El encargado técnico y el aprendiz no ven la pestaña Conexión.</summary>
    public bool VerConexion { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPagina), nameof(SubtituloPagina), nameof(EnMonitoreo), nameof(EnAlertas), nameof(EnTipos), nameof(EnConexion),
        nameof(MostrarRegistrar))]
    public partial PestanaSensores Pestana { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPagina), nameof(SubtituloPagina), nameof(EnMonitoreo), nameof(EnAlertas), nameof(EnTipos), nameof(EnConexion),
        nameof(EnRegistro), nameof(MostrarRegistrar), nameof(PuedeVolverInterno), nameof(EnLista), nameof(PestanaResaltada))]
    public partial RegistroSensorViewModel? Registro { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVolverInterno), nameof(EnLista))]
    public partial DetalleSensorViewModel? Detalle { get; private set; }

    public bool EnRegistro => Registro is not null;

    /// <summary>La lista (encabezado, pestañas y contenido) se muestra cuando no hay detalle abierto.</summary>
    public bool EnLista => Detalle is null || Registro is not null;

    public bool PuedeVolverInterno => Detalle is not null || Registro is not null;

    /// <summary>En el registro ninguna pestaña aparece activa.</summary>
    public PestanaSensores? PestanaResaltada => Registro is null ? Pestana : null;

    public bool EnMonitoreo => Registro is null && Pestana == PestanaSensores.Monitoreo;

    public bool EnAlertas => Registro is null && Pestana == PestanaSensores.Alertas;

    public bool EnTipos => Registro is null && Pestana == PestanaSensores.Tipos;

    public bool EnConexion => Registro is null && Pestana == PestanaSensores.Conexion;

    public bool MostrarRegistrar => PuedeGestionar && EnMonitoreo;

    public string TituloPagina => Registro is { } r ? (r.EsEdicion ? "Editar sensor" : "Registrar sensor") : Pestana switch
    {
        PestanaSensores.Alertas => "Alertas de sensores",
        PestanaSensores.Tipos => "Tipos de sensor",
        PestanaSensores.Conexion => "Conexión de sensores",
        _ => "Monitoreo en tiempo real",
    };

    public string SubtituloPagina => Registro is not null
        ? "Asocia el sensor a un lote, sublote o cultivo y define el rango óptimo para ese cultivo."
        : Pestana switch
        {
            PestanaSensores.Alertas => "Se generan cuando una lectura sale del rango definido para el cultivo y se dirigen al encargado del cultivo, en la aplicación y por Telegram cuando hay conexión.",
            PestanaSensores.Tipos => "Define la unidad, los decimales y el tiempo de vida de la lectura de cada tipo de sensor.",
            PestanaSensores.Conexion => "Configura el broker y los tópicos por los que llegan las lecturas desde la red local.",
            _ => "Valores actuales de cada sensor frente al rango óptimo de su cultivo. Cuando una lectura sale del rango se genera una alerta para el encargado del cultivo.",
        };

    // ── Monitoreo ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEnVivo), nameof(TextoPausar))]
    public partial bool Pausado { get; private set; }

    public string TextoEnVivo => Pausado ? "En pausa" : "En vivo";

    /// <summary>Hora de la lectura más reciente de los sensores visibles.</summary>
    [ObservableProperty]
    public partial string TextoUltimaLectura { get; private set; } = "Sin lecturas";

    public string TextoPausar => Pausado ? "Reanudar" : "Pausar";

    [ObservableProperty]
    public partial IReadOnlyList<AvisoSensor> Avisos { get; private set; } = [];

    [ObservableProperty]
    public partial string Activos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial int EnRango { get; private set; }

    [ObservableProperty]
    public partial int FueraDeRango { get; private set; }

    [ObservableProperty]
    public partial int Desconectados { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> OpcionesUnidad { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> OpcionesLote { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> OpcionesTipo { get; private set; } = [];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesEstado { get; } =
    [
        new(Todos, "Todos"),
        new(nameof(EstadoSensor.EnRango), "En rango"),
        new(nameof(EstadoSensor.FueraDeRango), "Fuera de rango"),
        new(nameof(EstadoSensor.Desconectado), "Desconectado"),
    ];

    [ObservableProperty]
    public partial string FiltroUnidad { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroLote { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroTipo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinCoincidencias), nameof(CultivoSinSensores))]
    public partial IReadOnlyList<TarjetaSensor> Tarjetas { get; private set; } = [];

    public bool CultivoSinSensores => Tarjetas.Count == 0 && Cultivo is not null && _enAlcance.Count == 0;

    public bool SinCoincidencias => Tarjetas.Count == 0 && !CultivoSinSensores;

    public string TextoCultivoSinSensores => $"Los sensores que registres quedarán vinculados a {Cultivo?.CultivoNombre}.";

    // ── Alertas ──
    [ObservableProperty]
    public partial string TextoPestanaAlertas { get; private set; } = "Alertas (0)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinAlertas))]
    public partial IReadOnlyList<FilaAlertaSensor> FilasAlertas { get; private set; } = [];

    public bool SinAlertas => FilasAlertas.Count == 0;

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesAlertaSensor { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesAlertaLote { get; private set; } = [];

    public IReadOnlyList<OpcionFiltro> OpcionesAlertaTipo { get; } = [new(Todos, "Todos"), new("Exceso", "Exceso"), new("Déficit", "Déficit")];

    [ObservableProperty]
    public partial string FiltroAlertaSensor { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroAlertaLote { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroAlertaTipo { get; set; } = Todos;

    // ── Tipos ──
    [ObservableProperty]
    public partial IReadOnlyList<FilaTipoSensor> Tipos { get; private set; } = [];

    [ObservableProperty]
    public partial string NombreTipo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MedidaTipo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DecimalesTipo { get; set; } = "1";

    [ObservableProperty]
    public partial string VidaTipo { get; set; } = "10";

    [ObservableProperty]
    public partial string DescripcionTipo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ImagenTipo { get; private set; } = string.Empty;

    // ── Conexión ──
    public ConexionFormulario Conexion { get; } = new();

    partial void OnPestanaChanged(PestanaSensores value)
    {
        Registro = null;
        Detalle = null;
    }

    partial void OnFiltroUnidadChanged(string value)
    {
        ActualizarOpcionesLote();
        Filtrar();
    }

    partial void OnFiltroLoteChanged(string value) => Filtrar();

    partial void OnFiltroTipoChanged(string value) => Filtrar();

    partial void OnFiltroEstadoChanged(string value) => Filtrar();

    partial void OnFiltroAlertaSensorChanged(string value) => FiltrarAlertas();

    partial void OnFiltroAlertaLoteChanged(string value) => FiltrarAlertas();

    partial void OnFiltroAlertaTipoChanged(string value) => FiltrarAlertas();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _alertas = await _servicio.ObtenerAlertasAsync(cancellationToken);
        Tipos = (await _servicio.ObtenerTiposAsync(cancellationToken)).Select(t => new FilaTipoSensor(t)).ToList();
        Conexion.Cargar(await _servicio.ObtenerConexionAsync(cancellationToken));
        Conexion.CargarOpciones(await _servicio.ObtenerOpcionesAsync(cancellationToken));
        Conexion.Probador = (servidor, puerto) => _servicio.ProbarConexionAsync(servidor, puerto);
        await RecargarAsync(cancellationToken);
        await CargarEstadoBrokerAsync(cancellationToken);
        IniciarEnVivo();
    }

    /// <summary>Panel «Estado del broker» (solo lo ve quien ve la pestaña Conexión). Un fallo no impide usar la página.</summary>
    private async Task CargarEstadoBrokerAsync(CancellationToken cancellationToken)
    {
        if (!VerConexion)
        {
            return;
        }

        try
        {
            Conexion.CargarEstado(await _servicio.ObtenerEstadoBrokerAsync(cancellationToken));
        }
        catch (ServicioDatosException)
        {
            Conexion.CargarEstado(new EstadoBroker(false, "—", 0, 0, 0, null));
        }
    }

    /// <summary>Cada cuánto se vuelven a pedir los valores y las alertas mientras la página está «En vivo».</summary>
    public static TimeSpan IntervaloEnVivo { get; set; } = TimeSpan.FromSeconds(5);

    private CancellationTokenSource? _enVivo;

    /// <summary>«En vivo»: refresca los valores cada <see cref="IntervaloEnVivo"/> salvo en pausa o con un formulario abierto.</summary>
    private void IniciarEnVivo()
    {
        if (_enVivo is not null || IntervaloEnVivo <= TimeSpan.Zero)
        {
            return;
        }

        var cts = _enVivo = new CancellationTokenSource();
        _ = RefrescarEnVivoAsync(cts.Token);
    }

    private async Task RefrescarEnVivoAsync(CancellationToken token)
    {
        using var temporizador = new PeriodicTimer(IntervaloEnVivo);
        try
        {
            while (await temporizador.WaitForNextTickAsync(token))
            {
                if (Pausado || Registro is not null || Detalle is not null)
                {
                    continue;
                }

                try
                {
                    _alertas = await _servicio.ObtenerAlertasAsync(token);
                    await RecargarAsync(token);
                    await CargarEstadoBrokerAsync(token);
                }
                catch (ServicioDatosException)
                {
                    // Un fallo pasajero (backend reiniciándose) no debe interrumpir el monitoreo: se reintenta en el siguiente ciclo.
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        _enVivo?.Cancel();
        _enVivo?.Dispose();
        _enVivo = null;
    }

    /// <summary>Volver cierra el registro (y regresa al detalle si se editaba) o el detalle.</summary>
    public void VolverInterno()
    {
        if (Registro is not null)
        {
            Registro = null;
        }
        else
        {
            Detalle = null;
        }
    }

    [RelayCommand]
    private void IrAPestana(PestanaSensores pestana)
    {
        Registro = null;
        Detalle = null;
        Pestana = pestana;
    }

    [RelayCommand]
    private void AlternarPausa() => Pausado = !Pausado;

    [RelayCommand]
    private async Task RegistrarAsync()
    {
        if (PuedeGestionar)
        {
            Registro = await CrearRegistroAsync(null);
        }
    }

    [RelayCommand]
    private async Task AbrirAsync(TarjetaSensor? tarjeta)
    {
        if (tarjeta is not null)
        {
            await AbrirDetalleAsync(tarjeta.Sensor);
        }
    }

    [RelayCommand]
    private async Task GuardarTipoAsync()
    {
        if (string.IsNullOrWhiteSpace(NombreTipo) || string.IsNullOrWhiteSpace(MedidaTipo))
        {
            return;
        }

        await _servicio.GuardarTipoAsync(new TipoSensor(
            string.Empty, NombreTipo.Trim(), MedidaTipo.Trim(), (int)TextosSensores.LeerNumero(DecimalesTipo), (int)TextosSensores.LeerNumero(VidaTipo),
            string.IsNullOrWhiteSpace(DescripcionTipo) ? "Sin descripción" : DescripcionTipo.Trim(), string.IsNullOrEmpty(ImagenTipo) ? null : ImagenTipo));
        Tipos = (await _servicio.ObtenerTiposAsync()).Select(t => new FilaTipoSensor(t)).ToList();
        CancelarTipo();
        _notificador.Mostrar("Tipo de sensor guardado");
    }

    [RelayCommand]
    private void CancelarTipo()
    {
        NombreTipo = string.Empty;
        MedidaTipo = string.Empty;
        DecimalesTipo = "1";
        VidaTipo = "10";
        DescripcionTipo = string.Empty;
        ImagenTipo = string.Empty;
    }

    [RelayCommand]
    private void ElegirImagenTipo()
    {
        if (_selector.SeleccionarImagen() is { } ruta)
        {
            ImagenTipo = System.IO.Path.GetFileName(ruta);
        }
    }

    [RelayCommand]
    private async Task GuardarConexionAsync()
    {
        if (!PuedeGestionar)
        {
            return;
        }

        await _servicio.GuardarConexionAsync(Conexion.AModelo());
        Conexion.ContrasenaGuardada();
        Conexion.Guardada = true;
    }

    [RelayCommand]
    private void CancelarConexion() => IrAPestana(PestanaSensores.Monitoreo);

    private async Task AbrirDetalleAsync(Sensor sensor)
    {
        var tipos = await _servicio.ObtenerTiposAsync();
        var detalle = new DetalleSensorViewModel(sensor, PuedeGestionar, tipos.FirstOrDefault(t => t.Nombre == sensor.Tipo)?.TiempoVidaMinutos ?? 10,
            EditarDesdeDetalleAsync, AlternarConexionAsync, EliminarAsync);
        await detalle.CargarAsync(_servicio);
        Detalle = detalle;
    }

    private async Task<RegistroSensorViewModel> CrearRegistroAsync(Sensor? sensor)
    {
        var registro = new RegistroSensorViewModel(sensor, Cultivo, await _servicio.ObtenerRegistradosAsync(), GuardarRegistroAsync, () => Registro = null,
            await _servicio.ObtenerOpcionesAsync())
        {
            Escuchador = topico => _servicio.EscucharTopicoAsync(topico),
        };
        return registro;
    }

    private async Task EditarDesdeDetalleAsync(Sensor sensor) => Registro = await CrearRegistroAsync(sensor);

    /// <summary>saveSensor + createSensor / saveSensorChanges del prototipo.</summary>
    private async Task GuardarRegistroAsync(SensorRegistrado registrado, Sensor? editado)
    {
        await _servicio.GuardarRegistradoAsync(registrado);
        var sensores = await _servicio.ObtenerSensoresAsync();
        var actual = editado is not null ? sensores.FirstOrDefault(s => s.Id == editado.Id) ?? editado : sensores.FirstOrDefault(s => s.Codigo == registrado.Codigo);
        if (actual is not null)
        {
            var estado = Sensor.EvaluarEstado(actual.Valor, registrado.Minimo, registrado.Maximo, registrado.Activo);
            var ubicacion = $"{registrado.UnidadProductiva} · {registrado.Lote} · {(registrado.Sublote == "Sin sublote" ? registrado.Cultivo : registrado.Sublote)}";
            var guardado = await _servicio.GuardarSensorAsync(actual with
            {
                Nombre = registrado.Nombre, Codigo = registrado.Codigo, Tipo = registrado.Tipo, Unidad = registrado.UnidadProductiva, Lote = registrado.Lote,
                Ubicacion = ubicacion, Minimo = registrado.Minimo, Maximo = registrado.Maximo, Medida = registrado.Medida, Estado = estado,
                Protocolo = registrado.Protocolo, Topico = registrado.Topico, Url = registrado.Url, Configuracion = registrado.Configuracion,
                Activo = registrado.Activo, Sublote = registrado.Sublote, Cultivo = registrado.Cultivo,
            });
            await RecargarAsync();
            if (editado is not null)
            {
                Registro = null;
                await AbrirDetalleAsync(guardado);
                _notificador.Mostrar("Sensor actualizado");
                return;
            }
        }
        else
        {
            var base_ = (registrado.Minimo + registrado.Maximo) / 2;
            var lecturas = Enumerable.Range(0, 8)
                .Select(i => Math.Round(base_ + (Math.Sin(i) * (registrado.Maximo - registrado.Minimo) * 0.05), 1)).ToList();
            await _servicio.GuardarSensorAsync(new Sensor(
                string.Empty, registrado.Nombre, registrado.Codigo, registrado.Ubicacion, registrado.UnidadProductiva, registrado.Lote, registrado.Tipo,
                Math.Round(base_, 1), registrado.Medida, registrado.Minimo, registrado.Maximo,
                registrado.Activo ? EstadoSensor.EnRango : EstadoSensor.Desconectado, "Hace unos segundos", lecturas,
                registrado.Protocolo, registrado.Topico, registrado.Url, registrado.Configuracion, registrado.Activo, registrado.Sublote, registrado.Cultivo,
                Cultivo?.UnidadId, Cultivo?.LoteId, Cultivo?.SubloteId, Cultivo?.CultivoId));
            await RecargarAsync();
        }

        Registro = null;
        Pestana = PestanaSensores.Monitoreo;
        _notificador.Mostrar("Sensor guardado");
    }

    /// <summary>toggleConnection: conecta o desconecta y recalcula el estado según el rango.</summary>
    private async Task AlternarConexionAsync(Sensor sensor)
    {
        var desconectar = sensor.Estado != EstadoSensor.Desconectado;
        var actualizado = sensor with
        {
            Estado = desconectar ? EstadoSensor.Desconectado : Sensor.EvaluarEstado(sensor.Valor, sensor.Minimo, sensor.Maximo, true),
            Actualizado = desconectar ? "Desconectado ahora" : "Conectado ahora",
        };
        await _servicio.GuardarSensorAsync(actualizado);
        await RecargarAsync();
        await AbrirDetalleAsync(actualizado);
    }

    private async Task EliminarAsync(Sensor sensor)
    {
        if (!await _dialogos.ConfirmarAsync("¿Eliminar sensor?", $"Se eliminará {sensor.Nombre} y dejará de recibir lecturas."))
        {
            return;
        }

        await _servicio.EliminarSensorAsync(sensor.Id);
        Detalle = null;
        Pestana = PestanaSensores.Monitoreo;
        await RecargarAsync();
        _notificador.Mostrar("Sensor eliminado");
    }

    private async Task RecargarAsync(CancellationToken cancellationToken = default)
    {
        _enAlcance = (await _servicio.ObtenerSensoresAsync(cancellationToken)).Where(s => TextosSensores.EnAlcance(s, Cultivo)).ToList();
        Activos = $"{_enAlcance.Count(s => s.Estado != EstadoSensor.Desconectado)} de {_enAlcance.Count}";
        EnRango = _enAlcance.Count(s => s.Estado == EstadoSensor.EnRango);
        FueraDeRango = _enAlcance.Count(s => s.Estado == EstadoSensor.FueraDeRango);
        Desconectados = _enAlcance.Count(s => s.Estado == EstadoSensor.Desconectado);
        TextoUltimaLectura = TextosSensores.UltimaLectura(_enAlcance.Max(s => s.UltimaLectura), DateTime.Today);
        Avisos = Cultivo is null
            ? _enAlcance.Where(s => s.Estado == EstadoSensor.FueraDeRango).Select(s => new AvisoSensor(
                $"{s.Condicion} de {s.Tipo.ToLower(TextosSensores.Cultura)}: {s.ValorTexto} {s.Medida}",
                $"{s.Nombre} ({s.Ubicacion}). Umbral {(s.Valor > s.Maximo ? "máximo" : "mínimo")} {TextosSensores.Numero(s.Valor > s.Maximo ? s.Maximo : s.Minimo)} {s.Medida}. Notificado al encargado del cultivo."))
                .ToList()
            : _enAlcance.Where(s => s.Estado == EstadoSensor.FueraDeRango).Select(s => new AvisoSensor(
                $"{s.Condicion} de {s.Tipo.ToLower(TextosSensores.Cultura)}: {s.ValorTexto} {s.Medida}",
                $"{s.Nombre} ({s.Ubicacion}). Rango óptimo {TextosSensores.Numero(s.Minimo)} - {TextosSensores.Numero(s.Maximo)} {s.Medida}. Notificado al encargado del cultivo."))
                .ToList();
        OpcionesUnidad = [new(Todos, "Todas"), .. _enAlcance.Select(s => s.Unidad).Distinct().Select(u => new KeyValuePair<string, string>(u, u))];
        OpcionesTipo = [new(Todos, "Todos"), .. _enAlcance.Select(s => s.Tipo).Distinct().Select(t => new KeyValuePair<string, string>(t, t))];
        ActualizarOpcionesLote();
        Filtrar();

        var nombres = _enAlcance.Select(s => s.Nombre).ToHashSet();
        var alertasAlcance = _alertas.Where(a => Cultivo is null || nombres.Contains(a.Sensor)).ToList();
        TextoPestanaAlertas = $"Alertas ({alertasAlcance.Count(a => a.Activa)})";
        OpcionesAlertaSensor = [new(Todos, "Todos"), .. alertasAlcance.Select(a => a.Sensor).Distinct().Select(s => new OpcionFiltro(s, s))];
        OpcionesAlertaLote = [new(Todos, "Todos"), .. alertasAlcance.Select(a => a.Lote).Distinct().Select(l => new OpcionFiltro(l, l))];
        FiltrarAlertas();
    }

    private void ActualizarOpcionesLote()
    {
        OpcionesLote = [new(Todos, "Todos"), .. _enAlcance.Where(s => FiltroUnidad == Todos || s.Unidad == FiltroUnidad)
            .Select(s => s.Lote).Distinct().Select(l => new KeyValuePair<string, string>(l, l))];
        if (OpcionesLote.All(o => o.Key != FiltroLote))
        {
            FiltroLote = Todos;
        }
    }

    private void Filtrar()
    {
        Tarjetas = _enAlcance
            .Where(s => FiltroUnidad == Todos || s.Unidad == FiltroUnidad)
            .Where(s => FiltroLote == Todos || s.Lote == FiltroLote)
            .Where(s => FiltroTipo == Todos || s.Tipo == FiltroTipo)
            .Where(s => FiltroEstado == Todos || s.Estado.ToString() == FiltroEstado)
            .Select(s => new TarjetaSensor(s))
            .ToList();
    }

    private void FiltrarAlertas()
    {
        var nombres = _enAlcance.Select(s => s.Nombre).ToHashSet();
        FilasAlertas = _alertas
            .Where(a => Cultivo is null || nombres.Contains(a.Sensor))
            .Where(a => FiltroAlertaSensor == Todos || a.Sensor == FiltroAlertaSensor)
            .Where(a => FiltroAlertaLote == Todos || a.Lote == FiltroAlertaLote)
            .Where(a => FiltroAlertaTipo == Todos || a.Tipo == FiltroAlertaTipo)
            .Select(a => new FilaAlertaSensor(a))
            .ToList();
    }
}

/// <summary>Formulario "Conexión global" (ConnectionScreen).</summary>
public sealed partial class ConexionFormulario : ObservableObject
{
    public IReadOnlyList<string> Protocolos { get; } = ["MQTT", "HTTP"];

    [ObservableProperty]
    public partial IReadOnlyList<string> Lotes { get; set; } = ["Lote 3 (Hortalizas)", "Lote 1 (Pancoger)"];

    [ObservableProperty]
    public partial IReadOnlyList<string> Sublotes { get; set; } = ["Sin sublote", "Sublote 3A", "Sublote 1B"];

    /// <summary>Comprueba el broker (lo asigna la página); null = prueba simulada.</summary>
    public Func<string, int, Task<PruebaConexion>>? Probador { get; set; }

    [ObservableProperty]
    public partial string MensajePrueba { get; private set; } = string.Empty;

    // ── Panel «Estado del broker» (valores de Figma hasta que se carga el estado real) ──

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEstadoBroker))]
    public partial bool BrokerConectado { get; private set; } = true;

    public string TextoEstadoBroker => BrokerConectado ? "Conectado" : "Desconectado";

    [ObservableProperty]
    public partial string Red { get; private set; } = "Local (sin internet)";

    [ObservableProperty]
    public partial string SensoresEscuchando { get; private set; } = "5 de 6";

    [ObservableProperty]
    public partial string MensajesUltimoMinuto { get; private set; } = "12";

    [ObservableProperty]
    public partial string UltimoMensaje { get; private set; } = "19:14:05";

    public void CargarEstado(EstadoBroker estado)
    {
        ArgumentNullException.ThrowIfNull(estado);
        BrokerConectado = estado.Conectado;
        Red = estado.Red;
        SensoresEscuchando = $"{estado.SensoresEscuchando} de {estado.SensoresTotal}";
        MensajesUltimoMinuto = estado.MensajesUltimoMinuto.ToString(CultureInfo.InvariantCulture);
        UltimoMensaje = estado.UltimoMensaje?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";
    }

    /// <summary>Con datos reales: lotes y sublotes de Territorio.</summary>
    public void CargarOpciones(OpcionesSensores opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        Lotes = opciones.Lotes;
        Sublotes = opciones.Sublotes;
        if (!Lotes.Contains(Lote))
        {
            Lote = Lotes.Count > 0 ? Lotes[0] : string.Empty;
        }

        if (!Sublotes.Contains(Sublote))
        {
            Sublote = Sublotes.Count > 0 ? Sublotes[0] : string.Empty;
        }
    }

    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Protocolo { get; set; } = "MQTT";

    [ObservableProperty]
    public partial string Servidor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Puerto { get; set; } = "1883";

    [ObservableProperty]
    public partial string Prefijo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Lote { get; set; } = "Lote 3 (Hortalizas)";

    [ObservableProperty]
    public partial string Sublote { get; set; } = "Sin sublote";

    [ObservableProperty]
    public partial string TopicosDefecto { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TopicosPersonalizados { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Usuario { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Contrasena { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoActiva))]
    public partial bool Activa { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDescubrimiento))]
    public partial bool Descubrimiento { get; set; } = true;

    public string TextoActiva => Activa ? "Sí" : "No";

    public string TextoDescubrimiento => Descubrimiento ? "Sí" : "No";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoGuardar))]
    public partial bool Guardada { get; set; }

    public string TextoGuardar => Guardada ? "Conexión guardada" : "Guardar conexión";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoProbar))]
    public partial bool Probada { get; set; }

    public string TextoProbar => Probada ? "Conexión correcta" : "Probar conexión";

    private bool _tieneContrasena;

    [RelayCommand]
    private async Task ProbarAsync()
    {
        if (Probador is null)
        {
            Probada = true;
            return;
        }

        var resultado = await Probador(Servidor.Trim(), (int)TextosSensores.LeerNumero(Puerto));
        Probada = resultado.Correcta;
        MensajePrueba = resultado.Mensaje;
    }

    public void Cargar(ConexionSensores conexion)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        Nombre = conexion.Nombre;
        Protocolo = conexion.Protocolo;
        Servidor = conexion.Servidor;
        Puerto = conexion.Puerto.ToString(CultureInfo.InvariantCulture);
        Prefijo = conexion.Prefijo;
        Lote = conexion.Lote;
        Sublote = conexion.Sublote;
        TopicosDefecto = conexion.TopicosDefecto;
        TopicosPersonalizados = conexion.TopicosPersonalizados;
        Usuario = conexion.Usuario;
        Activa = conexion.Activa;
        Descubrimiento = conexion.Descubrimiento;
        _tieneContrasena = conexion.TieneContrasena;
    }

    /// <summary>La contraseña no se conserva en texto: solo se indica que hay una guardada.</summary>
    public ConexionSensores AModelo() => new(
        Nombre.Trim(), Protocolo, Servidor.Trim(), (int)TextosSensores.LeerNumero(Puerto), Prefijo.Trim(), Lote, Sublote, TopicosDefecto, TopicosPersonalizados,
        Usuario.Trim(), _tieneContrasena || !string.IsNullOrEmpty(Contrasena), Activa, Descubrimiento,
        string.IsNullOrEmpty(Contrasena) ? null : Contrasena);

    /// <summary>Tras guardar, la contraseña escrita ya no se muestra: queda «guardada».</summary>
    public void ContrasenaGuardada()
    {
        _tieneContrasena = _tieneContrasena || !string.IsNullOrEmpty(Contrasena);
        Contrasena = string.Empty;
    }
}
