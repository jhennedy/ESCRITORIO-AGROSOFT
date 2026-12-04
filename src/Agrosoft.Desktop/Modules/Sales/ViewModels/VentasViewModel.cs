using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sales;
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

namespace Agrosoft.Desktop.Modules.Sales.ViewModels;

/// <summary>Textos y formatos compartidos de Ventas.</summary>
public static class TextosVentas
{
    public static string Dinero(decimal valor) => FormatoCo.Moneda(valor);

    public static string Kg(double valor) => $"{FormatoCo.Numero(valor, 0, 2)} kg";

    public static string Fecha(DateOnly fecha) => FormatoCo.Fecha(fecha);

    /// <summary>STATUS de Ventas.tsx.</summary>
    public static EstiloInsignia Estado(EstadoVenta estado) => estado switch
    {
        EstadoVenta.Pagada => new("Pagada", "#DCFCE7", "#166534"),
        EstadoVenta.PagoParcial => new("Pago parcial", "#E0F2FE", "#0369A1"),
        EstadoVenta.PendientePago => new("Pendiente de pago", "#FEF3C7", "#92400E"),
        _ => new("Anulada", "#F1F5F9", "#94A3B8"),
    };

    /// <summary>inCropScope de una venta: su propio vínculo o el de la cosecha vendida.</summary>
    public static bool EnAlcance(Venta venta, IEnumerable<Cosecha> cosechas, ContextoCultivo? cultivo)
    {
        if (cultivo is null)
        {
            return true;
        }

        var cosecha = cosechas.FirstOrDefault(c => c.Id == venta.CosechaId);
        return (venta.CultivoId ?? cosecha?.CultivoId) == cultivo.CultivoId;
    }
}

/// <summary>Pestaña de la página Ventas.</summary>
public enum PestanaVentas
{
    Ventas,
    Clientes,
}

/// <summary>Fila de la tabla de ventas.</summary>
public sealed record FilaVenta(Venta Venta)
{
    public string Fecha => TextosVentas.Fecha(Venta.Fecha);

    public string Factura => Venta.Factura;

    public string Cliente => Venta.Cliente;

    public string Productos => string.Join(", ", Venta.Lineas.Select(l => l.Producto));

    public string Cantidad => TextosVentas.Kg(Venta.Cantidad);

    public string Total => TextosVentas.Dinero(Venta.Total);

    public EstiloInsignia Estado => TextosVentas.Estado(Venta.Estado);
}

/// <summary>Fila de la tabla de clientes.</summary>
public sealed record FilaCliente(ClienteComercial Cliente)
{
    public string Nombre => Cliente.Nombre;

    public string Identificacion => $"{Cliente.TipoId} {Cliente.Identificacion}";

    public string Telefono => Cliente.Telefono;

    public string Correo => Cliente.Correo;

    public string Compras => Cliente.Compras.ToString(CultureInfo.InvariantCulture);

    public string Saldo => TextosVentas.Dinero(Cliente.SaldoPendiente);
}

/// <summary>
/// Comercial y Ventas (Ventas.tsx, lista y clientes): indicadores (la utilidad solo para el administrador), tabla de ventas
/// con filtros por fecha, cliente, productos y estado, y la pestaña Clientes con su tabla filtrable y "Nuevo cliente".
/// </summary>
public sealed partial class VentasViewModel : PageViewModel
{
    public const string Todos = "todos";

    private readonly IVentasService _ventas;
    private readonly ICosechasService _cosechas;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private IReadOnlyList<Venta> _enAlcance = [];
    private IReadOnlyList<ClienteComercial> _clientes = [];

    public VentasViewModel(
        IVentasService ventas, ICosechasService cosechas, ISessionService sesion, IPermissionService permisos,
        INavigationService navegacion, INotificador notificador, IContextoCultivo contexto)
        : base(PageCatalog.Obtener(PageKey.Ventas))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _ventas = ventas;
        _cosechas = cosechas;
        _navegacion = navegacion;
        _notificador = notificador;
        _contexto = contexto;
        var rol = sesion.SesionActual?.Usuario.Rol;
        EsAdministrador = rol == Rol.Administrador;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Ventas, AccionPermiso.Crear);
        NuevoCliente = new FormularioCliente();
    }

    public bool EsAdministrador { get; }

    public bool PuedeCrear { get; }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPagina), nameof(SubtituloPagina), nameof(TextoAccion))]
    public partial PestanaVentas Pestana { get; set; }

    public string TituloPagina => Pestana == PestanaVentas.Ventas ? "Comercial y Ventas" : "Clientes";

    public string SubtituloPagina => Pestana == PestanaVentas.Ventas
        ? "Vende directamente las cosechas disponibles, genera su factura y registra los pagos por consignación o transferencia."
        : "Compradores de la producción, con su historial de compras y saldo pendiente.";

    public string TextoAccion => Pestana == PestanaVentas.Ventas ? "Nueva venta" : "Nuevo cliente";

    // ── Ventas ──
    [ObservableProperty]
    public partial string VentasMes { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string PorCobrar { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Utilidad { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string KgVendidos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<FilaVenta> Filas { get; private set; } = [];

    [ObservableProperty]
    public partial bool CultivoSinVentas { get; private set; }

    public string TextoCultivoSinVentas => $"Las ventas que registres quedarán vinculadas a {Cultivo?.CultivoNombre}.";

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesCliente { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesProducto { get; private set; } = [];

    public IReadOnlyList<OpcionFiltro> OpcionesEstado { get; } =
        [new(Todos, "Todos"), .. Enum.GetValues<EstadoVenta>().Select(e => new OpcionFiltro(e.ToString(), TextosVentas.Estado(e).Texto))];

    [ObservableProperty]
    public partial string FiltroCliente { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroProducto { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FiltroFechaActivo))]
    public partial DateTime? Desde { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FiltroFechaActivo))]
    public partial DateTime? Hasta { get; private set; }

    [ObservableProperty]
    public partial DateTime? BorradorDesde { get; set; }

    [ObservableProperty]
    public partial DateTime? BorradorHasta { get; set; }

    [ObservableProperty]
    public partial bool MenuFechasAbierto { get; set; }

    public bool FiltroFechaActivo => Desde is not null || Hasta is not null;

    // ── Clientes ──
    [ObservableProperty]
    public partial IReadOnlyList<FilaCliente> Clientes { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesNombre { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpcionFiltro> OpcionesIdentificacion { get; private set; } = [];

    [ObservableProperty]
    public partial string FiltroNombre { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroIdentificacion { get; set; } = Todos;

    [ObservableProperty]
    public partial FormularioCliente NuevoCliente { get; private set; }

    /// <summary>Se incrementa con "Nuevo cliente" para que la vista lleve el foco al formulario.</summary>
    [ObservableProperty]
    public partial int SolicitudNuevoCliente { get; private set; }

    partial void OnFiltroClienteChanged(string value) => FiltrarVentas();

    partial void OnFiltroProductoChanged(string value) => FiltrarVentas();

    partial void OnFiltroEstadoChanged(string value) => FiltrarVentas();

    partial void OnFiltroNombreChanged(string value) => FiltrarClientes();

    partial void OnFiltroIdentificacionChanged(string value) => FiltrarClientes();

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
        if (Parametro is PestanaVentas pestana)
        {
            Pestana = pestana;
        }

        var ventas = await _ventas.ObtenerVentasAsync(cancellationToken);
        var cosechas = await _cosechas.ObtenerCosechasAsync(cancellationToken);
        _enAlcance = ventas.Where(v => TextosVentas.EnAlcance(v, cosechas, Cultivo)).ToList();
        _clientes = await _ventas.ObtenerClientesAsync(cancellationToken);

        var activas = _enAlcance.Where(v => v.Estado != EstadoVenta.Anulada).ToList();
        VentasMes = TextosVentas.Dinero(activas.Sum(v => v.Total));
        PorCobrar = TextosVentas.Dinero(activas.Sum(v => v.Total - v.Pagado));
        Utilidad = TextosVentas.Dinero(activas.Sum(v => v.Total - v.Costo));
        KgVendidos = TextosVentas.Kg(activas.Sum(v => v.Cantidad));
        CultivoSinVentas = Cultivo is not null && _enAlcance.Count == 0;
        OpcionesCliente = [new(Todos, "Todos"), .. _enAlcance.Select(v => v.Cliente).Distinct().Select(c => new OpcionFiltro(c, c))];
        OpcionesProducto = [new(Todos, "Todos"), .. _enAlcance.SelectMany(v => v.Lineas.Select(l => l.Producto)).Distinct().Select(p => new OpcionFiltro(p, p))];
        OpcionesNombre = [new(Todos, "Todos"), .. _clientes.Select(c => new OpcionFiltro(c.Nombre, c.Nombre))];
        OpcionesIdentificacion = [new(Todos, "Todos"), .. _clientes.Select(c => new OpcionFiltro(c.Identificacion, c.Identificacion))];
        FiltrarVentas();
        FiltrarClientes();
    }

    /// <summary>"Nueva venta" o "Nuevo cliente" según la pestaña.</summary>
    [RelayCommand]
    private void Accion()
    {
        if (!PuedeCrear)
        {
            return;
        }

        if (Pestana == PestanaVentas.Ventas)
        {
            _navegacion.NavegarA(PageKey.NuevaVenta);
        }
        else
        {
            SolicitudNuevoCliente++;
        }
    }

    [RelayCommand]
    private void Abrir(FilaVenta? fila)
    {
        if (fila is not null)
        {
            _navegacion.NavegarA(PageKey.DetalleVenta, fila.Venta.Id);
        }
    }

    [RelayCommand]
    private void AplicarFechas()
    {
        Desde = BorradorDesde;
        Hasta = BorradorHasta;
        MenuFechasAbierto = false;
        FiltrarVentas();
    }

    [RelayCommand]
    private void LimpiarFechas()
    {
        Desde = Hasta = null;
        MenuFechasAbierto = false;
        FiltrarVentas();
    }

    [RelayCommand]
    private async Task GuardarClienteAsync()
    {
        if (!PuedeCrear || NuevoCliente.Crear() is not { } cliente)
        {
            return;
        }

        await _ventas.GuardarClienteAsync(cliente);
        NuevoCliente = new FormularioCliente();
        await CargarAsync();
        _notificador.Mostrar("Cliente guardado correctamente");
    }

    [RelayCommand]
    private void CancelarCliente() => NuevoCliente = new FormularioCliente();

    private void FiltrarVentas()
    {
        Filas = _enAlcance.Where(v =>
                (FiltroCliente == Todos || v.Cliente == FiltroCliente)
                && (FiltroProducto == Todos || v.Lineas.Any(l => l.Producto == FiltroProducto))
                && (FiltroEstado == Todos || v.Estado.ToString() == FiltroEstado)
                && (Desde is not { } desde || v.Fecha >= DateOnly.FromDateTime(desde))
                && (Hasta is not { } hasta || v.Fecha <= DateOnly.FromDateTime(hasta)))
            .Select(v => new FilaVenta(v)).ToList();
    }

    private void FiltrarClientes()
    {
        Clientes = _clientes.Where(c =>
                (FiltroNombre == Todos || c.Nombre == FiltroNombre)
                && (FiltroIdentificacion == Todos || c.Identificacion == FiltroIdentificacion))
            .Select(c => new FilaCliente(c)).ToList();
    }
}

/// <summary>Formulario "Nuevo cliente": nombre e identificación obligatorios; NIT si la identificación lleva guion.</summary>
public sealed partial class FormularioCliente : ObservableObject
{
    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Identificacion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Telefono { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Correo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Direccion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Notas { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public ClienteComercial? Crear()
    {
        Error = string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(Identificacion) ? "Escribe el nombre y la identificación." : null;
        if (Error is not null)
        {
            return null;
        }

        var identificacion = Identificacion.Trim();
        return new ClienteComercial(string.Empty, Nombre.Trim(), identificacion, identificacion.Contains('-', StringComparison.Ordinal) ? "NIT" : "CC",
            Telefono.Trim(), Correo.Trim(), Direccion.Trim(), Notas.Trim(), 0, 0);
    }
}
