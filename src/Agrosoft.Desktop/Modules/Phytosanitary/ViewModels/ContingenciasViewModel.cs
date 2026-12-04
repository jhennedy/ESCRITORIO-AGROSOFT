using Agrosoft.Core.Auth;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Phytosanitary.ViewModels;

/// <summary>Textos y colores compartidos del control fitosanitario.</summary>
public static class TextosFitosanitario
{
    public static string Gravedad(GravedadContingencia gravedad) => gravedad switch
    {
        GravedadContingencia.Baja => "Baja",
        GravedadContingencia.Media => "Media",
        GravedadContingencia.Alta => "Alta",
        _ => "Crítica",
    };

    public static string Estado(EstadoContingencia estado) => estado switch
    {
        EstadoContingencia.Activa => "Activa",
        EstadoContingencia.EnSeguimiento => "En seguimiento",
        EstadoContingencia.Resuelta => "Resuelta",
        _ => "Cerrada",
    };

    public static EstiloInsignia EstadoTratamiento(EstadoTratamiento estado) => estado switch
    {
        Core.Phytosanitary.EstadoTratamiento.Programado => new("Programado", "#FEF3C7", "#92400E"),
        Core.Phytosanitary.EstadoTratamiento.EnEjecucion => new("En ejecución", "#DBEAFE", "#1D4ED8"),
        Core.Phytosanitary.EstadoTratamiento.Seguimiento => new("Seguimiento", "#E0F2FE", "#0369A1"),
        _ => new("Finalizado", "#DCFCE7", "#166534"),
    };

    public static EstiloInsignia Aprobacion(AprobacionTratamiento aprobacion) => aprobacion switch
    {
        AprobacionTratamiento.Pendiente => new("Por aprobar", "#FFF1F2", "#BE123C"),
        AprobacionTratamiento.Aprobado => new("Aprobado", "#DCFCE7", "#166534"),
        _ => new("Rechazado", "#FEE2E2", "#B91C1C"),
    };

    public static IReadOnlyList<KeyValuePair<GravedadContingencia, string>> Gravedades { get; } =
        Enum.GetValues<GravedadContingencia>().Select(g => KeyValuePair.Create(g, Gravedad(g))).ToList();

    public static IReadOnlyList<KeyValuePair<EstadoContingencia, string>> Estados { get; } =
        Enum.GetValues<EstadoContingencia>().Select(e => KeyValuePair.Create(e, Estado(e))).ToList();

    /// <summary>inCropScope: con un cultivo activo solo se ven sus registros.</summary>
    public static bool EnAlcance(string? cultivoId, ContextoCultivo? cultivo) => cultivo is null || cultivoId == cultivo.CultivoId;
}

/// <summary>Tarjeta de una contingencia.</summary>
public sealed record TarjetaContingencia(Contingencia Contingencia)
{
    public string Encabezado => $"{Contingencia.Tipo} · {Contingencia.Fecha:yyyy-MM-dd}";

    public string Nombre => Contingencia.Nombre;

    public string Resumen => Contingencia.Descripcion.Length > 100 ? Contingencia.Descripcion[..100] + "…" : Contingencia.Descripcion;

    public string Unidad => Contingencia.Unidad;

    public string Zona => Contingencia.Zona;

    public string Gravedad => $"Gravedad {TextosFitosanitario.Gravedad(Contingencia.Gravedad)}";

    public string Estado => TextosFitosanitario.Estado(Contingencia.Estado);
}

/// <summary>Vistas de la página Contingencias.</summary>
public enum VistaContingencias
{
    Lista,
    Registrar,
}

/// <summary>
/// Contingencias (Incidencias.tsx): pestañas Contingencias / Tratamientos / Aprobaciones, 4 contadores por estado,
/// tarjetas con editar, eliminar y "Ver detalle", "Registrar Contingencia" a página completa, detalle con cambio de estado
/// y edición en modal. Con un cultivo activo solo se ven y registran sus contingencias.
/// </summary>
public sealed partial class ContingenciasViewModel : PageViewModel
{
    private readonly IFitosanitarioService _servicio;
    private OpcionesFitosanitario? _opciones;
    private readonly INavigationService _navegacion;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private IReadOnlyList<Contingencia> _todas = [];

    public ContingenciasViewModel(
        IFitosanitarioService servicio, ISessionService sesion, IPermissionService permisos, INavigationService navegacion,
        IDialogService dialogos, INotificador notificador, IContextoCultivo contexto)
        : base(PageCatalog.Obtener(PageKey.Incidencias))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _navegacion = navegacion;
        _dialogos = dialogos;
        _notificador = notificador;
        _contexto = contexto;
        var usuario = sesion.SesionActual?.Usuario;
        Usuario = usuario?.NombreCompleto ?? "Usuario actual";
        var rol = usuario?.Rol;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Fitosanitario, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Fitosanitario, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Fitosanitario, AccionPermiso.Eliminar);
        Formulario = new RegistroContingencia(contexto.Actual, Usuario);
    }

    public string Usuario { get; }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    public partial VistaContingencias Vista { get; private set; }

    [ObservableProperty]
    public partial RegistroContingencia Formulario { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CultivoSinContingencias))]
    public partial IReadOnlyList<TarjetaContingencia> Tarjetas { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, int>> Resumen { get; private set; } = [];

    /// <summary>Con cultivo activo y sin registros se muestra "Este cultivo aún no tiene contingencias".</summary>
    public bool CultivoSinContingencias => Cultivo is not null && Tarjetas.Count == 0;

    public string TextoCultivoSinContingencias => $"Cuando registres una contingencia quedará vinculada a {Cultivo?.CultivoNombre}.";

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _todas = await _servicio.ObtenerContingenciasAsync(cancellationToken);
        _opciones = await _servicio.ObtenerOpcionesAsync(Cultivo?.CultivoId, cancellationToken);
        Construir();
    }

    [RelayCommand]
    private void IrATratamientos(string? seccion) => _navegacion.NavegarA(PageKey.Tratamientos, seccion);

    [RelayCommand]
    private void Registrar()
    {
        if (PuedeCrear)
        {
            Formulario = new RegistroContingencia(Cultivo, Usuario, _opciones);
            Vista = VistaContingencias.Registrar;
        }
    }

    [RelayCommand]
    private void VolverALista() => Vista = VistaContingencias.Lista;

    [RelayCommand]
    private async Task GuardarRegistroAsync()
    {
        if (Formulario.Validar() is { } error)
        {
            _notificador.Mostrar(error);
            return;
        }

        await _servicio.GuardarContingenciaAsync(Formulario.Crear());
        Vista = VistaContingencias.Lista;
        await RecargarAsync("Contingencia registrada correctamente");
    }

    [RelayCommand]
    private void VerDetalle(TarjetaContingencia? tarjeta)
    {
        if (tarjeta is not null)
        {
            _dialogos.Abrir(new DetalleContingenciaViewModel(tarjeta.Contingencia, PuedeEditar, CambiarEstadoAsync));
        }
    }

    [RelayCommand]
    private void Editar(TarjetaContingencia? tarjeta)
    {
        if (PuedeEditar && tarjeta is not null)
        {
            _dialogos.Abrir(new ContingenciaFormularioViewModel(tarjeta.Contingencia, _todas.Select(c => c.Unidad).Distinct().ToList(), Cultivo is not null, GuardarEdicionAsync));
        }
    }

    [RelayCommand]
    private async Task EliminarAsync(TarjetaContingencia? tarjeta)
    {
        if (!PuedeEliminar || tarjeta is null
            || !await _dialogos.ConfirmarAsync("¿Eliminar contingencia?", $"¿Eliminar la contingencia “{tarjeta.Nombre}”?", iconoKey: "Trash2"))
        {
            return;
        }

        await _servicio.EliminarContingenciaAsync(tarjeta.Contingencia.Id);
        await RecargarAsync("Contingencia eliminada correctamente");
    }

    private async Task GuardarEdicionAsync(Contingencia contingencia)
    {
        await _servicio.GuardarContingenciaAsync(contingencia);
        await RecargarAsync("Contingencia actualizada correctamente");
    }

    private async Task CambiarEstadoAsync(Contingencia contingencia, EstadoContingencia estado)
    {
        await _servicio.GuardarContingenciaAsync(contingencia with { Estado = estado });
        await RecargarAsync("Estado actualizado correctamente");
    }

    private async Task RecargarAsync(string mensaje)
    {
        await CargarAsync();
        _notificador.Mostrar(mensaje);
    }

    private void Construir()
    {
        var visibles = _todas.Where(c => TextosFitosanitario.EnAlcance(c.CultivoId, Cultivo)).ToList();
        Tarjetas = visibles.Select(c => new TarjetaContingencia(c)).ToList();
        Resumen =
        [
            new("Todas", visibles.Count),
            new("Activas", visibles.Count(c => c.Estado == EstadoContingencia.Activa)),
            new("En seguimiento", visibles.Count(c => c.Estado == EstadoContingencia.EnSeguimiento)),
            new("Resueltas", visibles.Count(c => c.Estado == EstadoContingencia.Resuelta)),
        ];
    }
}

/// <summary>
/// Formulario "Registrar Contingencia": unidad, lote, sublote y cultivo (bloqueados con un cultivo activo), EPA,
/// fecha, gravedad, estado, descripción obligatoria, evidencias y "Registrado por".
/// </summary>
public sealed partial class RegistroContingencia : ObservableObject
{
    public RegistroContingencia(ContextoCultivo? cultivo, string usuario, OpcionesFitosanitario? opciones = null)
    {
        Cultivo = cultivo;
        Epas = (opciones ?? OpcionesFitosanitario.Prototipo).Epas;
        Epa = Epas.Contains("Áfidos") ? "Áfidos" : Epas.FirstOrDefault() ?? string.Empty;
        RegistradoPor = usuario;
        Unidad = cultivo?.UnidadNombre ?? "Hortalizas";
        Lote = cultivo?.LoteNombre ?? "Lote 1";
        Sublote = cultivo is null ? "Sin sublote" : cultivo.SubloteNombre ?? "Sin sublote";
        CultivoAfectado = cultivo?.CultivoNombre ?? "Tomate";
    }

    public ContextoCultivo? Cultivo { get; }

    public bool Bloqueado => Cultivo is not null;

    public string RegistradoPor { get; }

    public IReadOnlyList<string> Unidades { get; } = ["Hortalizas", "Pancoger", "Frutales", "Vivero"];

    public IReadOnlyList<string> Lotes { get; } = ["Lote 1", "Lote 2", "Lote 3"];

    public IReadOnlyList<string> Sublotes { get; } = ["Sin sublote", "Sublote 1A", "Sublote 1B", "Sublote 3A"];

    public IReadOnlyList<string> Cultivos { get; } = ["Tomate", "Fríjol", "Lechuga", "Pepino"];

    public IReadOnlyList<string> Epas { get; }

    public IReadOnlyList<KeyValuePair<GravedadContingencia, string>> Gravedades => TextosFitosanitario.Gravedades;

    /// <summary>Al registrar no se ofrece "Cerrada".</summary>
    public IReadOnlyList<KeyValuePair<EstadoContingencia, string>> Estados { get; } =
        TextosFitosanitario.Estados.Where(e => e.Key != EstadoContingencia.Cerrada).ToList();

    [ObservableProperty]
    public partial string Unidad { get; set; }

    [ObservableProperty]
    public partial string Lote { get; set; }

    [ObservableProperty]
    public partial string Sublote { get; set; }

    [ObservableProperty]
    public partial string CultivoAfectado { get; set; }

    [ObservableProperty]
    public partial string Epa { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial GravedadContingencia Gravedad { get; set; }

    [ObservableProperty]
    public partial EstadoContingencia Estado { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int Evidencias { get; set; }

    /// <summary>Rutas de las fotografías elegidas.</summary>
    public IReadOnlyList<string> Fotos { get; set; } = [];

    public string? Validar() => string.IsNullOrWhiteSpace(Descripcion) ? "Escribe la descripción de la contingencia" : null;

    /// <summary>Tipo según la EPA, como registerIncidence del prototipo.</summary>
    public Contingencia Crear()
    {
        var tipo = Epa switch
        {
            "Mildiu" => "Enfermedad",
            "Deficiencia nutricional" => "Nutricional",
            _ => "Plaga",
        };
        var zona = Cultivo is { } c ? c.LoteNombre + (c.SubloteNombre is { } s ? $" · {s}" : string.Empty) : Lote;
        return new Contingencia(string.Empty, Epa, Cultivo?.UnidadId ?? string.Empty, Unidad, tipo, zona,
            DateOnly.FromDateTime(Fecha ?? DateTime.Today), Descripcion.Trim(), Gravedad, Estado, RegistradoPor, Evidencias,
            Cultivo?.LoteId, Cultivo?.SubloteId, Cultivo?.CultivoId, Fotos);
    }
}

/// <summary>Detalle de la contingencia (520 px) con "Cambiar estado..." y Aplicar para quien puede editar.</summary>
public sealed partial class DetalleContingenciaViewModel(
    Contingencia contingencia, bool puedeEditar, Func<Contingencia, EstadoContingencia, Task> alCambiarEstado) : DialogoViewModel
{
    public Contingencia Contingencia { get; } = contingencia;

    public bool PuedeEditar { get; } = puedeEditar;

    public string Codigo => $"CONTINGENCIA #{Contingencia.Id}";

    public IReadOnlyList<KeyValuePair<string, string>> Datos =>
    [
        new("Unidad", Contingencia.Unidad),
        new("Tipo", Contingencia.Tipo),
        new("Zona", Contingencia.Zona),
        new("Responsable", Contingencia.Responsable),
        new("Fecha", Contingencia.Fecha.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
        new("Evidencias", $"{Contingencia.Evidencias} fotografías"),
    ];

    public string Gravedad => $"Gravedad: {TextosFitosanitario.Gravedad(Contingencia.Gravedad)}";

    public string Estado => TextosFitosanitario.Estado(Contingencia.Estado);

    public IReadOnlyList<KeyValuePair<EstadoContingencia, string>> Estados => TextosFitosanitario.Estados;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AplicarCommand))]
    public partial EstadoContingencia? NuevoEstado { get; set; }

    private bool HayEstado() => NuevoEstado is not null;

    [RelayCommand(CanExecute = nameof(HayEstado))]
    private async Task AplicarAsync()
    {
        if (NuevoEstado is { } estado)
        {
            Cerrar();
            await alCambiarEstado(Contingencia, estado);
        }
    }
}

/// <summary>Modal "Editar contingencia" (560 px).</summary>
public sealed partial class ContingenciaFormularioViewModel : DialogoViewModel
{
    private readonly Contingencia _original;
    private readonly Func<Contingencia, Task> _alGuardar;

    public ContingenciaFormularioViewModel(Contingencia original, IReadOnlyList<string> unidades, bool unidadBloqueada, Func<Contingencia, Task> alGuardar)
    {
        _original = original;
        _alGuardar = alGuardar;
        Unidades = unidades;
        UnidadBloqueada = unidadBloqueada;
        Nombre = original.Nombre;
        Tipo = original.Tipo;
        Fecha = original.Fecha.ToDateTime(TimeOnly.MinValue);
        Unidad = original.Unidad;
        Zona = original.Zona;
        Gravedad = original.Gravedad;
        Estado = original.Estado;
        Responsable = original.Responsable;
        Descripcion = original.Descripcion;
    }

    public override double Ancho => 560;

    public IReadOnlyList<string> Unidades { get; }

    public bool UnidadBloqueada { get; }

    public IReadOnlyList<KeyValuePair<GravedadContingencia, string>> Gravedades => TextosFitosanitario.Gravedades;

    public IReadOnlyList<KeyValuePair<EstadoContingencia, string>> Estados => TextosFitosanitario.Estados;

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Tipo { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; }

    [ObservableProperty]
    public partial string Unidad { get; set; }

    [ObservableProperty]
    public partial string Zona { get; set; }

    [ObservableProperty]
    public partial GravedadContingencia Gravedad { get; set; }

    [ObservableProperty]
    public partial EstadoContingencia Estado { get; set; }

    [ObservableProperty]
    public partial string Responsable { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (new[] { Nombre, Tipo, Unidad, Zona, Responsable, Descripcion }.Any(string.IsNullOrWhiteSpace) || Fecha is null)
        {
            Error = "Completa los campos obligatorios (*).";
            return;
        }

        await _alGuardar(_original with
        {
            Nombre = Nombre.Trim(),
            Tipo = Tipo.Trim(),
            Fecha = DateOnly.FromDateTime(Fecha.Value),
            Unidad = Unidad,
            Zona = Zona.Trim(),
            Gravedad = Gravedad,
            Estado = Estado,
            Responsable = Responsable.Trim(),
            Descripcion = Descripcion.Trim(),
        });
        Cerrar();
    }
}
