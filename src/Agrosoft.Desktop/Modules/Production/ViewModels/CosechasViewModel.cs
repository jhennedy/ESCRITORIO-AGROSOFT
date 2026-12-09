using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Production.ViewModels;

/// <summary>
/// Fila de la tabla de cosechas con lo vendido y lo disponible. Vendido y disponible son null cuando el rol no puede ver
/// las ventas (el aprendiz no tiene «ventas.ver»): entonces se muestra «—».
/// </summary>
public sealed record FilaCosecha(Cosecha Cosecha, double? Vendido, double? Disponible)
{
    public string Cultivo => Cosecha.Cultivo;

    public string Unidad => Cosecha.Unidad;

    public string Cantidad => $"{FormatoCo.Numero(Cosecha.Cantidad, 0, 2)} {Cosecha.UnidadMedida}";

    public string VendidoTexto => Vendido is { } v ? $"{FormatoCo.Numero(v, 0, 2)} kg" : SinDato;

    public string DisponibleTexto => Disponible is { } d ? $"{FormatoCo.Numero(d, 0, 2)} kg" : SinDato;

    private const string SinDato = "—";

    public string Fecha => Cosecha.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string Responsable => Cosecha.Responsable;

    public EstiloInsignia Calidad => CosechasViewModel.EstiloCalidad(Cosecha.Calidad);
}

/// <summary>
/// Cosechas (Cosechas.tsx): 4 indicadores, tabla con cantidad, vendido, disponible, calidad y acciones (observaciones,
/// editar, eliminar). Las cosechas nuevas se registran al finalizar un cultivo en el detalle de la unidad: en ese caso la
/// página se abre con el formulario y, al guardar, el cultivo queda finalizado y se vuelve a la pestaña Cultivos.
/// Con un cultivo activo solo se ven sus cosechas.
/// </summary>
public sealed partial class CosechasViewModel : PageViewModel
{
    private readonly ICosechasService _servicio;
    private readonly IVentasService _ventas;
    private readonly ITerritorioService _territorio;
    private readonly INavigationService _navegacion;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private IReadOnlyList<Cosecha> _todas = [];

    public CosechasViewModel(
        ICosechasService servicio, IVentasService ventas, ITerritorioService territorio, ISessionService sesion, IPermissionService permisos,
        INavigationService navegacion, IDialogService dialogos, INotificador notificador, IContextoCultivo contexto)
        : base(PageCatalog.Obtener(PageKey.Cosechas))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _ventas = ventas;
        _territorio = territorio;
        _navegacion = navegacion;
        _dialogos = dialogos;
        _notificador = notificador;
        _contexto = contexto;
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Produccion, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Produccion, AccionPermiso.Eliminar);
    }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinCosechas), nameof(CultivoSinCosechas))]
    public partial IReadOnlyList<FilaCosecha> Filas { get; private set; } = [];

    public bool SinCosechas => Filas.Count == 0 && Cultivo is null;

    public bool CultivoSinCosechas => Filas.Count == 0 && Cultivo is not null;

    public string TextoCultivoSinCosechas => $"Las cosechas se registran al finalizar el cultivo {Cultivo?.CultivoNombre}.";

    [ObservableProperty]
    public partial string Total { get; private set; } = "0";

    [ObservableProperty]
    public partial string ProduccionKg { get; private set; } = "0 kg";

    [ObservableProperty]
    public partial string Excelentes { get; private set; } = "0";

    [ObservableProperty]
    public partial string EsteMes { get; private set; } = "0";

    public static EstiloInsignia EstiloCalidad(CalidadCosecha calidad) => calidad switch
    {
        CalidadCosecha.Excelente => new("Excelente", "#DCFCE7", "#15803D"),
        CalidadCosecha.Buena => new("Buena", "#EFF6FF", "#1D4ED8"),
        CalidadCosecha.Regular => new("Regular", "#FFFBEB", "#92400E"),
        _ => new("Baja", "#FFF5F5", "#DC2626"),
    };

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        await RecargarAsync(cancellationToken);
        if (Parametro is CosechaPendiente pendiente && PuedeEditar)
        {
            _dialogos.Abrir(new CosechaFormularioViewModel(null, pendiente, Cultivo, GuardarAsync, CancelarPendiente));
        }
    }

    [RelayCommand]
    private void VerObservaciones(FilaCosecha? fila)
    {
        if (fila is not null)
        {
            _dialogos.Abrir(new ObservacionesCosechaViewModel(fila.Cosecha));
        }
    }

    [RelayCommand]
    private void Editar(FilaCosecha? fila)
    {
        if (PuedeEditar && fila is not null)
        {
            _dialogos.Abrir(new CosechaFormularioViewModel(fila.Cosecha, null, Cultivo, GuardarAsync, null));
        }
    }

    [RelayCommand]
    private async Task EliminarAsync(FilaCosecha? fila)
    {
        if (!PuedeEliminar || fila is null
            || !await _dialogos.ConfirmarAsync("¿Eliminar cosecha?", "Esta acción no se puede deshacer."))
        {
            return;
        }

        await _servicio.EliminarCosechaAsync(fila.Cosecha.Id);
        await RecargarAsync();
        _notificador.Mostrar("Cosecha eliminada");
    }

    /// <summary>"Finalizar cultivo y registrar la primera cosecha": vuelve a la pestaña Cultivos de la unidad.</summary>
    [RelayCommand]
    private void IrAFinalizarCultivo()
    {
        if (Cultivo is { } cultivo)
        {
            _navegacion.NavegarA(PageKey.DetalleUnidad, new AbrirDetalleUnidad(cultivo.UnidadId, PestanaDetalleUnidad.Cultivos));
        }
    }

    private void CancelarPendiente(CosechaPendiente pendiente) =>
        _navegacion.NavegarA(PageKey.DetalleUnidad, new AbrirDetalleUnidad(pendiente.UnidadId, PestanaDetalleUnidad.Cultivos));

    private async Task GuardarAsync(Cosecha cosecha, CosechaPendiente? pendiente)
    {
        var esNueva = string.IsNullOrEmpty(cosecha.Id);
        await _servicio.GuardarCosechaAsync(cosecha);
        if (pendiente is not null)
        {
            // Al guardar la cosecha el cultivo queda finalizado con la fecha de hoy.
            var cultivos = await _territorio.ObtenerCultivosAsync(pendiente.UnidadId);
            if (cultivos.FirstOrDefault(c => c.Id == pendiente.CultivoId) is { } cultivo)
            {
                await _territorio.GuardarCultivoAsync(cultivo with
                {
                    Estado = EstadoCultivo.Finalizado,
                    FechaFinalizacion = DateOnly.FromDateTime(DateTime.Today),
                });
            }

            _notificador.Mostrar("Cultivo finalizado y cosecha registrada");
            _navegacion.NavegarA(PageKey.DetalleUnidad, new AbrirDetalleUnidad(pendiente.UnidadId, PestanaDetalleUnidad.Cultivos));
            return;
        }

        await RecargarAsync();
        _notificador.Mostrar(esNueva ? "Cosecha registrada correctamente" : "Cosecha actualizada correctamente");
    }

    private async Task RecargarAsync(CancellationToken cancellationToken = default)
    {
        _todas = await _servicio.ObtenerCosechasAsync(cancellationToken);
        var ventas = await VentasVisiblesAsync(cancellationToken);
        var visibles = _todas.Where(c => Cultivo is null || c.CultivoId == Cultivo.CultivoId).ToList();
        Filas = visibles.Select(c => ventas is null
            ? new FilaCosecha(c, null, null)
            : new FilaCosecha(c, InventarioCosechas.KgVendidos(c.Id, ventas), InventarioCosechas.KgDisponibles(c, ventas))).ToList();
        Total = visibles.Count.ToString(FormatoCo.Cultura);
        ProduccionKg = $"{FormatoCo.Numero(visibles.Where(c => c.UnidadMedida == "kg").Sum(c => c.Cantidad), 0, 2)} kg";
        Excelentes = visibles.Count(c => c.Calidad == CalidadCosecha.Excelente).ToString(FormatoCo.Cultura);
        EsteMes = visibles.Count(c => c.Fecha is { Year: 2026, Month: 8 }).ToString(FormatoCo.Cultura);
    }

    /// <summary>
    /// Ventas para calcular lo vendido y lo disponible. Si el servidor no deja verlas (403: el aprendiz no tiene
    /// «ventas.ver»), devuelve null y la página de cosechas se muestra igual, sin esas dos columnas de datos.
    /// </summary>
    private async Task<IReadOnlyList<Venta>?> VentasVisiblesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _ventas.ObtenerVentasAsync(cancellationToken);
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return null;
        }
    }
}

/// <summary>
/// Modal "Registrar Cosecha" / "Editar Cosecha" (520 px). Con una cosecha pendiente o un cultivo activo, la unidad y el
/// cultivo quedan bloqueados y se muestra el aviso de que el cultivo quedará finalizado.
/// </summary>
public sealed partial class CosechaFormularioViewModel : DialogoViewModel
{
    private readonly Cosecha? _original;
    private readonly CosechaPendiente? _pendiente;
    private readonly ContextoCultivo? _cultivo;
    private readonly Func<Cosecha, CosechaPendiente?, Task> _alGuardar;
    private readonly Action<CosechaPendiente>? _alCancelarPendiente;

    public CosechaFormularioViewModel(
        Cosecha? original, CosechaPendiente? pendiente, ContextoCultivo? cultivo,
        Func<Cosecha, CosechaPendiente?, Task> alGuardar, Action<CosechaPendiente>? alCancelarPendiente)
    {
        _original = original;
        _pendiente = pendiente;
        _cultivo = cultivo;
        _alGuardar = alGuardar;
        _alCancelarPendiente = alCancelarPendiente;
        Bloqueado = pendiente is not null || cultivo is not null;
        Unidades = pendiente is not null ? [new(pendiente.UnidadId, pendiente.UnidadNombre)]
            : cultivo is not null && original is null ? [new(cultivo.UnidadId, cultivo.UnidadNombre)]
            : UnidadesPrototipo;
        UnidadId = original?.UnidadId ?? pendiente?.UnidadId ?? cultivo?.UnidadId ?? "1";
        if (Unidades.All(u => u.Key != UnidadId) && original is not null)
        {
            Unidades = [new(original.UnidadId, original.Unidad), .. Unidades];
        }

        Cultivo = original?.Cultivo ?? pendiente?.CultivoNombre ?? string.Empty;
        Cantidad = original is null ? string.Empty : original.Cantidad.ToString(CultureInfo.InvariantCulture);
        UnidadMedida = original?.UnidadMedida ?? "kg";
        Fecha = (original?.Fecha ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
        Responsable = original?.Responsable ?? string.Empty;
        Calidad = original?.Calidad ?? CalidadCosecha.Buena;
        Observaciones = original?.Observaciones ?? string.Empty;
    }

    /// <summary>UNIDADES_OPT del prototipo.</summary>
    private static readonly IReadOnlyList<KeyValuePair<string, string>> UnidadesPrototipo =
    [
        new("1", "Cultivo de Tomate Norte"),
        new("2", "Invernadero Principal"),
        new("4", "Vivero Agrosoft"),
        new("5", "Cultivo de Lechuga Sur"),
    ];

    public bool EsNueva => _original is null;

    public string TituloModal => EsNueva ? "Registrar Cosecha" : "Editar Cosecha";

    public string TextoGuardar => EsNueva ? "Registrar cosecha" : "Guardar cambios";

    public bool Bloqueado { get; }

    public bool HayPendiente => _pendiente is not null;

    public string AvisoPendiente => $"Al guardar la cosecha, el cultivo {_pendiente?.CultivoNombre} quedará finalizado.";

    public string UbicacionPendiente => _pendiente is { } p ? $"{p.UnidadNombre} · {p.LoteNombre} · {p.SubloteNombre}" : string.Empty;

    public IReadOnlyList<KeyValuePair<string, string>> Unidades { get; }

    public IReadOnlyList<string> UnidadesMedida { get; } = ["kg", "unidades", "toneladas", "cajas"];

    public IReadOnlyList<KeyValuePair<CalidadCosecha, string>> Calidades { get; } =
        Enum.GetValues<CalidadCosecha>().Select(c => KeyValuePair.Create(c, CosechasViewModel.EstiloCalidad(c).Texto)).ToList();

    [ObservableProperty]
    public partial string UnidadId { get; set; }

    [ObservableProperty]
    public partial string Cultivo { get; set; }

    [ObservableProperty]
    public partial string Cantidad { get; set; }

    [ObservableProperty]
    public partial string UnidadMedida { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; }

    [ObservableProperty]
    public partial string Responsable { get; set; }

    [ObservableProperty]
    public partial CalidadCosecha Calidad { get; set; }

    [ObservableProperty]
    public partial string Observaciones { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Cancelar una cosecha pendiente vuelve a la pestaña Cultivos.</summary>
    public override void AlCerrar()
    {
        if (_pendiente is not null && !_guardada)
        {
            _alCancelarPendiente?.Invoke(_pendiente);
        }
    }

    private bool _guardada;

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var cantidad = double.TryParse(Cantidad.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) ? valor : 0;
        Error = string.IsNullOrWhiteSpace(Cultivo) || cantidad < 1 || Fecha is null || string.IsNullOrWhiteSpace(Responsable)
            ? "Completa el cultivo, una cantidad mayor que 0, la fecha y el responsable."
            : null;
        if (Error is not null)
        {
            return;
        }

        var unidad = Unidades.FirstOrDefault(u => u.Key == UnidadId).Value ?? string.Empty;
        var cosecha = new Cosecha(
            _original?.Id ?? string.Empty, UnidadId, unidad, Cultivo.Trim(), cantidad, UnidadMedida, DateOnly.FromDateTime(Fecha!.Value),
            Responsable.Trim(), Calidad, Observaciones.Trim(),
            _original?.LoteId ?? _pendiente?.LoteId ?? _cultivo?.LoteId,
            _original?.SubloteId ?? (_pendiente is { SubloteId.Length: > 0 } p ? p.SubloteId : _cultivo?.SubloteId),
            _original?.CultivoId ?? _pendiente?.CultivoId ?? _cultivo?.CultivoId);
        _guardada = true;
        Cerrar();
        await _alGuardar(cosecha, _pendiente);
    }
}

/// <summary>Modal de observaciones de una cosecha (420 px).</summary>
public sealed partial class ObservacionesCosechaViewModel(Cosecha cosecha) : DialogoViewModel
{
    public override double Ancho => 420;

    public Cosecha Cosecha { get; } = cosecha;

    public string Subtitulo => $"{Cosecha.Unidad} · {Cosecha.Fecha:yyyy-MM-dd}";

    public bool SinObservaciones => string.IsNullOrWhiteSpace(Cosecha.Observaciones);
}
