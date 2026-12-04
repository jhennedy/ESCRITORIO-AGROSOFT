using Agrosoft.Core.Auth;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Security;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Finance.ViewModels;

/// <summary>Formatos compartidos del módulo Finanzas (money de Finanzas.tsx: "$ 289.000").</summary>
public static class FormatoFinanzas
{
    public static string Dinero(decimal valor) => FormatoCo.MonedaEntera(valor);

    public static string Porcentaje(double valor) => valor.ToString("0.0", FormatoCo.Cultura) + " %";
}

/// <summary>Fila de la tabla de transacciones.</summary>
public sealed record FilaTransaccion(TransaccionFinanciera Transaccion)
{
    public bool EsIngreso => Transaccion.Tipo == TipoTransaccion.Ingreso;

    public string FechaHora => $"{Transaccion.FechaHora:dd/MM/yyyy} · {Transaccion.FechaHora:HH:mm}";

    public EstiloInsignia Tipo => EsIngreso ? new("Ingreso", "#DCFCE7", "#166534") : new("Egreso", "#FEE7E7", "#B92F2F");

    public string Categoria => Transaccion.Categoria;

    public string Descripcion => Transaccion.Descripcion;

    public string Monto => (EsIngreso ? "+ " : "– ") + FormatoFinanzas.Dinero(Transaccion.Monto);

    /// <summary>OriginBadge.</summary>
    public EstiloInsignia Origen => Transaccion.Origen switch
    {
        "venta" => new("Automática · venta", "#E7F0F5", "#365F78"),
        "actividad" => new("Automática · actividad", "#E7F0F5", "#365F78"),
        "compra" => new("Automática · compra", "#E7F0F5", "#365F78"),
        _ => new("Manual", "#F1F5F9", "#64748B"),
    };

    public string Usuario => Transaccion.Usuario;

    public string Relacionado => Transaccion.Relacionado;
}

/// <summary>
/// Finanzas (Finanzas.tsx): pestañas Finanzas / Metas de producción, 4 indicadores calculados con los filtros,
/// tabla con filtros por fecha, tipo, categoría, origen y usuario, pie con el rango y "Limpiar filtros".
/// Solo el administrador ve el módulo; "Registrar transacción" requiere permiso de creación.
/// </summary>
public sealed partial class FinanzasViewModel : PageViewModel
{
    public const string Todos = "todos";

    /// <summary>Rango por defecto del prototipo (DEFAULT_FROM / DEFAULT_TO).</summary>
    public static readonly DateTime DesdePorDefecto = new(2026, 11, 1);

    public static readonly DateTime HastaPorDefecto = new(2026, 11, 9);

    private readonly IFinanzasService _servicio;
    private readonly INavigationService _navegacion;
    private IReadOnlyList<TransaccionFinanciera> _transacciones = [];

    public FinanzasViewModel(IFinanzasService servicio, ISessionService sesion, IPermissionService permisos, INavigationService navegacion)
        : base(PageCatalog.Obtener(PageKey.Finanzas))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _navegacion = navegacion;
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeCrear = rol is { } r && permisos.Puede(r, ModuloSistema.Finanzas, AccionPermiso.Crear);
    }

    public bool PuedeCrear { get; }

    public IReadOnlyList<OpcionFiltro> OpcionesTipo { get; } = [new(Todos, "Todos"), new("ingreso", "Ingreso"), new("egreso", "Egreso")];

    public IReadOnlyList<OpcionFiltro> OpcionesOrigen { get; } = [new(Todos, "Todos"), new("automatica", "Automática"), new("manual", "Manual")];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesCategoria { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesUsuario { get; private set; } = [];

    [ObservableProperty]
    public partial string FiltroTipo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroCategoria { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroOrigen { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroUsuario { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FiltroFechaActivo))]
    public partial DateTime? Desde { get; private set; } = DesdePorDefecto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FiltroFechaActivo))]
    public partial DateTime? Hasta { get; private set; } = HastaPorDefecto;

    /// <summary>Fechas del menú "Fecha y hora" antes de pulsar Aplicar.</summary>
    [ObservableProperty]
    public partial DateTime? BorradorDesde { get; set; } = DesdePorDefecto;

    [ObservableProperty]
    public partial DateTime? BorradorHasta { get; set; } = HastaPorDefecto;

    [ObservableProperty]
    public partial bool MenuFechasAbierto { get; set; }

    public bool FiltroFechaActivo => Desde != DesdePorDefecto || Hasta != HastaPorDefecto;

    [ObservableProperty]
    public partial IReadOnlyList<FilaTransaccion> Filas { get; private set; } = [];

    [ObservableProperty]
    public partial string Ingresos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Egresos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Balance { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Automaticas { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Pie { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HayFiltros { get; private set; }

    partial void OnFiltroTipoChanged(string value) => Filtrar();

    partial void OnFiltroCategoriaChanged(string value) => Filtrar();

    partial void OnFiltroOrigenChanged(string value) => Filtrar();

    partial void OnFiltroUsuarioChanged(string value) => Filtrar();

    /// <summary>Al abrir el menú de fechas, el borrador parte de las fechas aplicadas.</summary>
    partial void OnMenuFechasAbiertoChanged(bool value)
    {
        if (value)
        {
            BorradorDesde = Desde;
            BorradorHasta = Hasta;
        }
    }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _transacciones = await _servicio.ObtenerTransaccionesAsync(cancellationToken);
        OpcionesCategoria = [new(Todos, "Todas"), .. _transacciones.Select(t => t.Categoria).Distinct().Select(c => new OpcionFiltro(c, c))];
        OpcionesUsuario = [new(Todos, "Todos"), .. _transacciones.Select(t => t.Usuario).Distinct().Select(u => new OpcionFiltro(u, u))];
        Filtrar();
    }

    [RelayCommand]
    private void AplicarFechas()
    {
        Desde = BorradorDesde;
        Hasta = BorradorHasta;
        MenuFechasAbierto = false;
        Filtrar();
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        FiltroTipo = FiltroCategoria = FiltroOrigen = FiltroUsuario = Todos;
        Desde = DesdePorDefecto;
        Hasta = HastaPorDefecto;
        Filtrar();
    }

    [RelayCommand]
    private void RegistrarTransaccion()
    {
        if (PuedeCrear)
        {
            _navegacion.NavegarA(PageKey.RegistrarTransaccion);
        }
    }

    [RelayCommand]
    private void IrA(PageKey pagina) => _navegacion.NavegarA(pagina);

    private void Filtrar()
    {
        var filtradas = _transacciones.Where(t =>
        {
            var fecha = t.FechaHora.Date;
            return (FiltroTipo == Todos || (FiltroTipo == "ingreso") == (t.Tipo == TipoTransaccion.Ingreso))
                && (FiltroCategoria == Todos || t.Categoria == FiltroCategoria)
                && (Desde is not { } desde || fecha >= desde.Date)
                && (Hasta is not { } hasta || fecha <= hasta.Date)
                && (FiltroUsuario == Todos || t.Usuario == FiltroUsuario)
                && (FiltroOrigen == Todos || (FiltroOrigen == "automatica") == (t.Origen != "manual"));
        }).ToList();

        var ingresos = filtradas.Where(t => t.Tipo == TipoTransaccion.Ingreso).Sum(t => t.Monto);
        var egresos = filtradas.Where(t => t.Tipo == TipoTransaccion.Egreso).Sum(t => t.Monto);
        Ingresos = FormatoFinanzas.Dinero(ingresos);
        Egresos = FormatoFinanzas.Dinero(egresos);
        Balance = FormatoFinanzas.Dinero(ingresos - egresos);
        Automaticas = $"{filtradas.Count(t => t.Origen != "manual")} de {filtradas.Count} transacciones";
        Filas = filtradas.Select(t => new FilaTransaccion(t)).ToList();
        Pie = $"Del {Fecha(Desde)} al {Fecha(Hasta)} · {filtradas.Count} transacciones";
        HayFiltros = FiltroTipo != Todos || FiltroCategoria != Todos || FiltroOrigen != Todos || FiltroUsuario != Todos || FiltroFechaActivo;
    }

    private static string Fecha(DateTime? fecha) => fecha is { } f ? f.ToString("dd/MM/yyyy", FormatoCo.Cultura) : "—";
}
