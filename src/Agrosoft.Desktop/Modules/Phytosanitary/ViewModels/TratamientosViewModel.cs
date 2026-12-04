using Agrosoft.Core.Auth;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Phytosanitary.ViewModels;

/// <summary>Sección de la página Tratamientos.</summary>
public enum SeccionTratamientos
{
    Tratamientos,
    Aprobaciones,
}

/// <summary>Fila de la tabla de tratamientos y tarjeta de aprobación.</summary>
public sealed partial class FilaTratamiento(Tratamiento tratamiento) : ObservableObject
{
    public Tratamiento Tratamiento { get; } = tratamiento;

    public string Fecha => Tratamiento.FechaAplicacion.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public string Nombre => Tratamiento.Nombre;

    public string Origen => Tratamiento.Origen;

    public string Ubicacion => $"{Tratamiento.Unidad} · {Tratamiento.Lote}";

    public string CultivoSublote => $"{Tratamiento.Cultivo} · {Tratamiento.Sublote}";

    public string Producto => Tratamiento.Producto;

    public string Dosis => Tratamiento.Dosis;

    public string Metodo => Tratamiento.Metodo;

    public string Responsable => Tratamiento.Responsable;

    public EstiloInsignia Estado => TextosFitosanitario.EstadoTratamiento(Tratamiento.Estado);

    public EstiloInsignia Aprobacion => TextosFitosanitario.Aprobacion(Tratamiento.Aprobacion);

    public string Costo => FormatoCo.Moneda(Tratamiento.Costo);

    public string Lugar => $"{Fecha} · {Tratamiento.Unidad} · {Tratamiento.Lote} · {Tratamiento.Cultivo}";

    public string ProductoYDosis => $"{Tratamiento.Producto} · {Tratamiento.Dosis}";

    public bool Pendiente => Tratamiento.Aprobacion == AprobacionTratamiento.Pendiente;

    /// <summary>Observaciones que escribe el administrador antes de aprobar o rechazar.</summary>
    [ObservableProperty]
    public partial string Observaciones { get; set; } = tratamiento.Observaciones;

    /// <summary>Mensaje del encargado técnico según la decisión del administrador.</summary>
    public string MensajeTecnico => Tratamiento.Aprobacion switch
    {
        AprobacionTratamiento.Pendiente => "Esperando la decisión del administrador. Aún no lo apliques.",
        AprobacionTratamiento.Aprobado => $"Aprobado por {Tratamiento.DecididoPor ?? "el administrador"}: ya puedes hacer el tratamiento.",
        _ => $"Rechazado por {Tratamiento.DecididoPor ?? "el administrador"}: no lo apliques. Corrígelo según las observaciones y vuelve a enviarlo.",
    };
}

/// <summary>
/// Tratamientos (Tratamientos.tsx): pestañas Contingencias / Tratamientos / Aprobaciones; tabla con filtros por método,
/// estado y aprobación; "Registrar tratamiento" a página completa; detalle en modal; aprobaciones con observaciones
/// (aprobar o rechazar: administrador) y seguimiento de los envíos propios (encargado técnico), que puede corregir
/// y reenviar un tratamiento rechazado.
/// </summary>
public sealed partial class TratamientosViewModel : PageViewModel
{
    public const string Todos = "todos";

    private readonly IFitosanitarioService _servicio;
    private OpcionesFitosanitario? _opciones;
    private readonly INavigationService _navegacion;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private readonly Usuario? _usuario;
    private IReadOnlyList<Tratamiento> _todos = [];
    private string? _corrigiendo;

    public TratamientosViewModel(
        IFitosanitarioService servicio, ISessionService sesion, IPermissionService permisos, INavigationService navegacion,
        IDialogService dialogos, INotificador notificador, IContextoCultivo contexto)
        : base(PageCatalog.Obtener(PageKey.Tratamientos))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _navegacion = navegacion;
        _dialogos = dialogos;
        _notificador = notificador;
        _contexto = contexto;
        _usuario = sesion.SesionActual?.Usuario;
        var rol = _usuario?.Rol;
        EsAdministrador = rol == Rol.Administrador;
        EsTecnico = rol == Rol.Tecnico;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Fitosanitario, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Fitosanitario, AccionPermiso.Editar);
        PuedeAprobar = EsAdministrador && rol is { } a && permisos.Puede(a, ModuloSistema.Fitosanitario, AccionPermiso.Aprobar);
        Formulario = new RegistroTratamiento(contexto.Actual);
    }

    public bool EsAdministrador { get; }

    public bool EsTecnico { get; }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeAprobar { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    public partial SeccionTratamientos Seccion { get; set; }

    /// <summary>True mientras se muestra el formulario de registro o corrección.</summary>
    [ObservableProperty]
    public partial bool Registrando { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloFormulario), nameof(TextoGuardar))]
    public partial RegistroTratamiento Formulario { get; private set; }

    public string TituloFormulario => _corrigiendo is null ? "Registrar tratamiento" : "Corregir tratamiento";

    public string TextoGuardar => _corrigiendo is null ? "Registrar tratamiento" : "Guardar y volver a enviar";

    [ObservableProperty]
    public partial string FiltroMetodo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroAprobacion { get; set; } = Todos;

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesMetodo { get; private set; } = [];

    public IReadOnlyList<OpcionFiltro> OpcionesEstado { get; } =
        [new(Todos, "Todos"), .. Enum.GetValues<EstadoTratamiento>().Select(e => new OpcionFiltro(e.ToString(), TextosFitosanitario.EstadoTratamiento(e).Texto))];

    public IReadOnlyList<OpcionFiltro> OpcionesAprobacion { get; } =
        [new(Todos, "Todas"), .. Enum.GetValues<AprobacionTratamiento>().Select(a => new OpcionFiltro(a.ToString(), TextosFitosanitario.Aprobacion(a).Texto))];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CultivoSinTratamientos))]
    public partial IReadOnlyList<FilaTratamiento> Filas { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinAprobaciones))]
    public partial IReadOnlyList<FilaTratamiento> Aprobaciones { get; private set; } = [];

    public bool SinAprobaciones => Aprobaciones.Count == 0;

    public string TextoSinAprobaciones => EsTecnico
        ? "No tienes tratamientos enviados a aprobación."
        : "No hay tratamientos pendientes de aprobación.";

    private int _enAlcance;

    public bool CultivoSinTratamientos => Cultivo is not null && _enAlcance == 0;

    public string TextoCultivoSinTratamientos => $"Los tratamientos que registres quedarán vinculados a {Cultivo?.CultivoNombre}.";

    partial void OnFiltroMetodoChanged(string value) => Construir();

    partial void OnFiltroEstadoChanged(string value) => Construir();

    partial void OnFiltroAprobacionChanged(string value) => Construir();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (Parametro is "aprobaciones")
        {
            Seccion = SeccionTratamientos.Aprobaciones;
        }

        _todos = await _servicio.ObtenerTratamientosAsync(cancellationToken);
        _opciones = await _servicio.ObtenerOpcionesAsync(Cultivo?.CultivoId, cancellationToken);
        Construir();
    }

    [RelayCommand]
    private void ElegirSeccion(SeccionTratamientos seccion) => Seccion = seccion;

    [RelayCommand]
    private void IrAContingencias() => _navegacion.NavegarA(PageKey.Incidencias);

    [RelayCommand]
    private void Registrar()
    {
        if (!PuedeCrear)
        {
            return;
        }

        _corrigiendo = null;
        Formulario = new RegistroTratamiento(Cultivo, _opciones);
        Registrando = true;
    }

    [RelayCommand]
    private void CerrarFormulario()
    {
        _corrigiendo = null;
        Registrando = false;
    }

    [RelayCommand]
    private void VerDetalle(FilaTratamiento? fila)
    {
        if (fila is null)
        {
            return;
        }

        var puedeCorregir = EsTecnico && PuedeEditar && fila.Tratamiento.CreadoPorId == _usuario?.Id
            && fila.Tratamiento.Aprobacion == AprobacionTratamiento.Rechazado;
        _dialogos.Abrir(new DetalleTratamientoViewModel(fila.Tratamiento, puedeCorregir, Corregir));
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        Formulario.Error = Formulario.Validar();
        if (_usuario is null || Formulario.Error is not null)
        {
            return;
        }

        var original = _corrigiendo is null ? null : _todos.FirstOrDefault(t => t.Id == _corrigiendo);
        var nuevo = Formulario.Crear(original, _usuario, EsAdministrador);
        await _servicio.GuardarTratamientoAsync(nuevo);
        var mensajeExito = original is not null
            ? "Tratamiento corregido y enviado a aprobación"
            : EsAdministrador ? "Tratamiento registrado correctamente" : "Tratamiento registrado y enviado a aprobación";
        CerrarFormulario();
        await CargarAsync();
        _notificador.Mostrar(mensajeExito);
    }

    [RelayCommand]
    private Task AprobarAsync(FilaTratamiento? fila) => DecidirAsync(fila, AprobacionTratamiento.Aprobado);

    [RelayCommand]
    private Task RechazarAsync(FilaTratamiento? fila) => DecidirAsync(fila, AprobacionTratamiento.Rechazado);

    private async Task DecidirAsync(FilaTratamiento? fila, AprobacionTratamiento decision)
    {
        if (!PuedeAprobar || fila is null || _usuario is null
            || fila.Tratamiento.CreadoPorRol != Rol.Tecnico || fila.Tratamiento.Aprobacion != AprobacionTratamiento.Pendiente)
        {
            return;
        }

        await _servicio.GuardarTratamientoAsync(fila.Tratamiento with
        {
            Aprobacion = decision,
            DecididoPor = _usuario.NombreCompleto,
            Observaciones = fila.Observaciones.Trim(),
        });
        await CargarAsync();
        _notificador.Mostrar(decision == AprobacionTratamiento.Aprobado ? "Tratamiento aprobado" : "Tratamiento rechazado");
    }

    /// <summary>"Corregir y volver a enviar" desde el detalle de un tratamiento rechazado.</summary>
    private void Corregir(Tratamiento tratamiento)
    {
        _corrigiendo = tratamiento.Id;
        Formulario = RegistroTratamiento.Desde(tratamiento, Cultivo, _opciones);
        OnPropertyChanged(nameof(TituloFormulario));
        OnPropertyChanged(nameof(TextoGuardar));
        Registrando = true;
    }

    private void Construir()
    {
        var enAlcance = _todos.Where(t => TextosFitosanitario.EnAlcance(t.CultivoId, Cultivo)).ToList();
        _enAlcance = enAlcance.Count;
        OpcionesMetodo = [new(Todos, "Todos"), .. enAlcance.Select(t => t.Metodo).Distinct().Select(m => new OpcionFiltro(m, m))];
        Filas = enAlcance.Where(t =>
                (FiltroMetodo == Todos || t.Metodo == FiltroMetodo)
                && (FiltroEstado == Todos || t.Estado.ToString() == FiltroEstado)
                && (FiltroAprobacion == Todos || t.Aprobacion.ToString() == FiltroAprobacion))
            .Select(t => new FilaTratamiento(t)).ToList();

        // Aprobaciones: el administrador ve los pendientes de los técnicos; el técnico, todos los suyos.
        Aprobaciones = enAlcance.Where(t => t.CreadoPorRol == Rol.Tecnico
                && (EsAdministrador ? t.Aprobacion == AprobacionTratamiento.Pendiente : EsTecnico && t.CreadoPorId == _usuario?.Id))
            .Select(t => new FilaTratamiento(t)).ToList();
    }
}

/// <summary>Formulario "Registrar tratamiento" / "Corregir tratamiento".</summary>
public sealed partial class RegistroTratamiento : ObservableObject
{
    public RegistroTratamiento(ContextoCultivo? cultivo, OpcionesFitosanitario? opciones = null)
    {
        Cultivo = cultivo;
        var listas = opciones ?? OpcionesFitosanitario.Prototipo;
        Responsables = listas.Responsables;
        Origenes = listas.Origenes;
        Responsable = Responsables.Contains("Laura Gómez") ? "Laura Gómez" : Responsables.FirstOrDefault() ?? string.Empty;
        Origen = Origenes.Contains("Infestación de áfidos") ? "Infestación de áfidos" : Origenes.FirstOrDefault() ?? string.Empty;
        CultivoNombre = cultivo?.CultivoNombre ?? "Tomate";
        Lote = cultivo?.LoteNombre ?? "Lote 3";
        Sublote = cultivo is null ? "Sin sublote" : cultivo.SubloteNombre ?? "Sin sublote";
    }

    public ContextoCultivo? Cultivo { get; }

    public bool Bloqueado => Cultivo is not null;

    public IReadOnlyList<string> Tipos { get; } = ["Fungicida", "Insecticida", "Herbicida", "Preventivo", "Otro"];

    public IReadOnlyList<string> Cultivos { get; } = ["Tomate", "Pepino", "Lechuga", "Fríjol"];

    public IReadOnlyList<string> Lotes { get; } = ["Lote 1", "Lote 2", "Lote 3"];

    public IReadOnlyList<string> Sublotes { get; } = ["Sin sublote", "Sublote 1A", "Sublote 1B", "Sublote 3A"];

    public IReadOnlyList<string> Responsables { get; }

    public IReadOnlyList<string> Metodos { get; } = ["Aspersión foliar", "Aplicación dirigida", "Fertirriego", "Drench"];

    public IReadOnlyList<string> Origenes { get; }

    public IReadOnlyList<KeyValuePair<EstadoTratamiento, string>> Estados { get; } =
        Enum.GetValues<EstadoTratamiento>().Select(e => KeyValuePair.Create(e, TextosFitosanitario.EstadoTratamiento(e).Texto)).ToList();

    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Tipo { get; set; } = "Fungicida";

    [ObservableProperty]
    public partial string CultivoNombre { get; set; }

    [ObservableProperty]
    public partial string Unidad { get; set; } = "Hortalizas";

    [ObservableProperty]
    public partial string Lote { get; set; }

    [ObservableProperty]
    public partial string Sublote { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial string Responsable { get; set; }

    [ObservableProperty]
    public partial string Producto { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Dosis { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Metodo { get; set; } = "Aspersión foliar";

    [ObservableProperty]
    public partial string Origen { get; set; }

    [ObservableProperty]
    public partial EstadoTratamiento Estado { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public static RegistroTratamiento Desde(Tratamiento t, ContextoCultivo? cultivo, OpcionesFitosanitario? opciones = null) => new(cultivo, opciones)
    {
        Nombre = t.Nombre,
        Tipo = t.Tipo,
        CultivoNombre = t.Cultivo,
        Unidad = t.Unidad,
        Lote = t.Lote,
        Sublote = t.Sublote,
        Fecha = t.FechaAplicacion.ToDateTime(TimeOnly.MinValue),
        Responsable = t.Responsable,
        Producto = t.Producto,
        Dosis = t.Dosis,
        Metodo = t.Metodo,
        Origen = t.Origen,
        Estado = t.Estado,
    };

    public string? Validar() =>
        string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(Producto) || string.IsNullOrWhiteSpace(Dosis) || Fecha is null
            ? "Completa los campos obligatorios (*)."
            : null;

    /// <summary>
    /// Tratamiento nuevo o corregido. El del administrador queda aprobado; el del técnico (o una corrección) queda por aprobar.
    /// Costo: dosis × 1.200, mínimo $ 48.000 (o $ 118.400 si la dosis no es numérica), como el prototipo.
    /// </summary>
    public Tratamiento Crear(Tratamiento? original, Usuario usuario, bool esAdministrador)
    {
        var numero = new string(Dosis.TakeWhile(c => char.IsDigit(c) || c is '.' or ',').ToArray()).Replace(',', '.');
        var costo = decimal.TryParse(numero, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var dosis) && dosis > 0
            ? Math.Max(48000, dosis * 1200)
            : 118400;
        var nuevo = original is null && esAdministrador;
        var enCultivo = original is null && Cultivo is not null;
        return new Tratamiento(
            original?.Id ?? string.Empty, Nombre.Trim(), Tipo,
            enCultivo ? Cultivo!.CultivoNombre : CultivoNombre,
            enCultivo ? Cultivo!.UnidadNombre : Unidad,
            enCultivo ? Cultivo!.LoteNombre : Lote,
            enCultivo ? Cultivo!.SubloteNombre ?? "Sin sublote" : Sublote,
            DateOnly.FromDateTime(Fecha ?? DateTime.Today), Responsable, Producto.Trim(), Dosis.Trim(), Metodo, Origen, Estado,
            nuevo ? AprobacionTratamiento.Aprobado : AprobacionTratamiento.Pendiente, costo, original?.Observaciones ?? string.Empty,
            original?.CreadoPorRol ?? (esAdministrador ? Rol.Administrador : Rol.Tecnico),
            original?.CreadoPorId ?? usuario.Id,
            nuevo ? usuario.NombreCompleto : null,
            original?.CultivoId ?? (enCultivo ? Cultivo!.CultivoId : null));
    }
}

/// <summary>Detalle del tratamiento (600 px) con "Corregir y volver a enviar" para el técnico que lo registró.</summary>
public sealed partial class DetalleTratamientoViewModel(Tratamiento tratamiento, bool puedeCorregir, Action<Tratamiento> alCorregir) : DialogoViewModel
{
    public override double Ancho => 600;

    public Tratamiento Tratamiento { get; } = tratamiento;

    public bool PuedeCorregir { get; } = puedeCorregir;

    public IReadOnlyList<KeyValuePair<string, string>> Datos =>
    [
        new("Fecha de aplicación", Tratamiento.FechaAplicacion.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
        new("Tipo", Tratamiento.Tipo),
        new("Ubicación", $"{Tratamiento.Unidad} · {Tratamiento.Lote} · {Tratamiento.Sublote}"),
        new("Cultivo", Tratamiento.Cultivo),
        new("Producto y dosis", $"{Tratamiento.Producto} · {Tratamiento.Dosis}"),
        new("Método", Tratamiento.Metodo),
        new("Responsable", Tratamiento.Responsable),
        new("Origen", Tratamiento.Origen),
        new("Estado", TextosFitosanitario.EstadoTratamiento(Tratamiento.Estado).Texto),
        new("Aprobación", TextosFitosanitario.Aprobacion(Tratamiento.Aprobacion).Texto),
        new("Costo", FormatoCo.Moneda(Tratamiento.Costo)),
        new("Observaciones", string.IsNullOrWhiteSpace(Tratamiento.Observaciones) ? "Sin observaciones" : Tratamiento.Observaciones),
    ];

    [RelayCommand]
    private void Corregir()
    {
        Cerrar();
        alCorregir(Tratamiento);
    }
}
