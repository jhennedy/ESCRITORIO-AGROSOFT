using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Sales.ViewModels;

/// <summary>Datos de la factura compartidos por el detalle y la factura completa (SalesInvoice.tsx).</summary>
public sealed record DatosFactura(Venta Venta, ClienteComercial? Cliente)
{
    public string Numero => Venta.Factura;

    public string Emision => TextosVentas.Fecha(Venta.Fecha);

    public string Vencimiento => TextosVentas.Fecha(Venta.Vencimiento);

    public string Estado => TextosVentas.Estado(Venta.Estado).Texto;

    /// <summary>URL pública que codifica el QR (publicInvoicePath).</summary>
    public string UrlPublica => $"https://agrosoft.co/factura-publica/{Uri.EscapeDataString(Venta.Factura)}";

    public string ClienteNombre => Cliente?.Nombre ?? Venta.Cliente;

    public string ClienteIdentificacion => Cliente is { } c ? $"{c.TipoId} {c.Identificacion}" : string.Empty;

    public string ClienteDireccion => Cliente?.Direccion ?? string.Empty;

    public string ClienteCorreo => Cliente?.Correo ?? string.Empty;

    public string Total => TextosVentas.Dinero(Venta.Total);

    public IReadOnlyList<FilaLineaVenta> Lineas { get; } = Venta.Lineas.Select(l => new FilaLineaVenta(l)).ToList();
}

/// <summary>Fila de "Productos vendidos" y de la factura.</summary>
public sealed record FilaLineaVenta(LineaVenta Linea)
{
    public string Producto => InventarioCosechas.NormalizarNombre(Linea.Producto);

    public string Cosecha => Linea.LoteProduccion;

    public string Ubicacion => Linea.Ubicacion;

    public string Cantidad => TextosVentas.Kg(Linea.Cantidad);

    public string Precio => TextosVentas.Dinero(Linea.PrecioKg);

    public string Total => TextosVentas.Dinero(Linea.Total);
}

/// <summary>Fila de la tabla de pagos.</summary>
public sealed record FilaPago(PagoVenta Pago)
{
    public string Fecha => TextosVentas.Fecha(Pago.Fecha);

    public string Metodo => Pago.Metodo;

    public string Monto => TextosVentas.Dinero(Pago.Monto);

    public string Moneda => Pago.Moneda;

    public string Referencia => Pago.Referencia;
}

/// <summary>
/// Detalle de venta (SaleDetail de Ventas.tsx): estado, indicadores, productos vendidos, pagos, factura con QR,
/// "Registrar pago" (quien puede editar) y "Anular venta" con motivo (quien puede eliminar: administrador).
/// </summary>
public sealed partial class DetalleVentaViewModel : PageViewModel
{
    private readonly IVentasService _servicio;
    private readonly INavigationService _navegacion;
    private readonly string _usuario;

    public DetalleVentaViewModel(IVentasService servicio, ISessionService sesion, IPermissionService permisos, INavigationService navegacion)
        : base(PageCatalog.Obtener(PageKey.DetalleVenta))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _navegacion = navegacion;
        var usuario = sesion.SesionActual?.Usuario;
        _usuario = usuario?.NombreCompleto ?? string.Empty;
        var rol = usuario?.Rol;
        EsAdministrador = rol == Rol.Administrador;
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Ventas, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Ventas, AccionPermiso.Eliminar);
    }

    public bool EsAdministrador { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public IReadOnlyList<string> Metodos { get; } = ["Transferencia", "Consignación"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloVenta), nameof(Subtitulo), nameof(Estado), nameof(TotalTexto), nameof(Pagado), nameof(Saldo),
        nameof(CantidadProductos), nameof(Pagos), nameof(SinPagos), nameof(Factura), nameof(Anulada), nameof(AyudaSaldo))]
    [NotifyCanExecuteChangedFor(nameof(AnularCommand))]
    public partial Venta? Venta { get; private set; }

    public string TituloVenta => Venta is null ? string.Empty : $"Venta {Venta.Factura}";

    public string Subtitulo => Venta is { } v ? $"{v.Cliente} · {TextosVentas.Fecha(v.Fecha)} · Vendedor: {v.Vendedor}" : string.Empty;

    public EstiloInsignia? Estado => Venta is { } v ? TextosVentas.Estado(v.Estado) : null;

    public string TotalTexto => TextosVentas.Dinero(Venta?.Total ?? 0);

    public string Pagado => TextosVentas.Dinero(Venta?.Pagado ?? 0);

    public string Saldo => TextosVentas.Dinero(Venta?.Saldo ?? 0);

    public string AyudaSaldo => $"Saldo pendiente: {Saldo}";

    public string CantidadProductos => (Venta?.Lineas.Count ?? 0).ToString(CultureInfo.InvariantCulture);

    public IReadOnlyList<FilaPago> Pagos => Venta?.Pagos.Select(p => new FilaPago(p)).ToList() ?? [];

    public bool SinPagos => Pagos.Count == 0;

    [ObservableProperty]
    public partial DatosFactura? Factura { get; private set; }

    public bool Anulada => Venta?.Estado == EstadoVenta.Anulada;

    /// <summary>Resalta "Registrar pago" al llegar con "Guardar y registrar pago".</summary>
    [ObservableProperty]
    public partial bool EnfocarPago { get; private set; }

    [ObservableProperty]
    public partial string Metodo { get; set; } = "Transferencia";

    [ObservableProperty]
    public partial string Monto { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Referencia { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Motivo { get; set; } = string.Empty;

    /// <summary>Aviso informativo tras guardar un pago o anular.</summary>
    [ObservableProperty]
    public partial string? Aviso { get; private set; }

    partial void OnVentaChanged(Venta? value) => Factura = value is null ? null : new DatosFactura(value, _cliente);

    private ClienteComercial? _cliente;

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var (id, enfocar) = Parametro switch
        {
            AbrirVenta abrir => (abrir.VentaId, abrir.EnfocarPago),
            string texto => (texto, false),
            _ => (null, false),
        };
        EnfocarPago = enfocar;
        var ventas = await _servicio.ObtenerVentasAsync(cancellationToken);
        var venta = ventas.FirstOrDefault(v => v.Id == id) ?? ventas.LastOrDefault();
        _cliente = venta is null ? null : (await _servicio.ObtenerClientesAsync(cancellationToken)).FirstOrDefault(c => c.Id == venta.ClienteId);
        Venta = venta;
    }

    [RelayCommand]
    private void VerFactura()
    {
        if (Venta is { } venta)
        {
            _navegacion.NavegarA(PageKey.Factura, venta.Id);
        }
    }

    [RelayCommand]
    private async Task GuardarPagoAsync()
    {
        if (!PuedeEditar || Venta is not { } venta)
        {
            return;
        }

        var monto = decimal.TryParse(Monto.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'), NumberStyles.Number,
            CultureInfo.InvariantCulture, out var valor) ? valor : 0;
        if (monto <= 0 || monto > venta.Saldo)
        {
            Aviso = "Ingresa un monto válido que no supere el saldo.";
            return;
        }

        var pago = new PagoVenta($"p-{DateTime.Now.Ticks}", DateOnly.FromDateTime(DateTime.Today), Metodo, monto, "COP",
            string.IsNullOrWhiteSpace(Referencia) ? "Sin referencia" : Referencia.Trim());
        var pagado = venta.Pagado + monto;
        Venta = await _servicio.GuardarVentaAsync(venta with
        {
            Pagado = pagado,
            Pagos = [.. venta.Pagos, pago],
            Estado = pagado >= venta.Total ? EstadoVenta.Pagada : EstadoVenta.PagoParcial,
        });
        Monto = Referencia = string.Empty;
        Aviso = "Pago guardado correctamente.";
    }

    private bool PuedeAnular() => PuedeEliminar && Venta is { Estado: not EstadoVenta.Anulada };

    [RelayCommand(CanExecute = nameof(PuedeAnular))]
    private async Task AnularAsync()
    {
        if (Venta is not { } venta)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Motivo))
        {
            Aviso = "Escribe el motivo de la anulación.";
            return;
        }

        Venta = await _servicio.GuardarVentaAsync(venta with
        {
            Estado = EstadoVenta.Anulada,
            Anulacion = new AnulacionVenta(Motivo.Trim(), DateTime.Now, _usuario),
        });
        Aviso = "Venta anulada y kg reintegrados a las cosechas.";
    }
}

/// <summary>Factura de venta completa (InvoiceDocument) con Imprimir y Descargar.</summary>
public sealed partial class FacturaViewModel(IVentasService servicio) : PageViewModel(PageCatalog.Obtener(PageKey.Factura))
{
    [ObservableProperty]
    public partial DatosFactura? Factura { get; private set; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var ventas = await servicio.ObtenerVentasAsync(cancellationToken);
        var venta = ventas.FirstOrDefault(v => v.Id == Parametro as string) ?? ventas.LastOrDefault();
        if (venta is null)
        {
            return;
        }

        var clientes = await servicio.ObtenerClientesAsync(cancellationToken);
        Factura = new DatosFactura(venta, clientes.FirstOrDefault(c => c.Id == venta.ClienteId) ?? clientes.FirstOrDefault());
    }
}
