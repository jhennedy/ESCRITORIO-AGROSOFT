using System.Collections.ObjectModel;
using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Production;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Sales.ViewModels;

/// <summary>Línea de producto de una venta nueva (DraftLine), con su validación contra los kg disponibles.</summary>
public sealed partial class LineaBorrador : ObservableObject
{
    private readonly NuevaVentaViewModel _venta;

    public LineaBorrador(NuevaVentaViewModel venta, string cosechaId = "", string cantidad = "", string precio = "")
    {
        _venta = venta;
        CosechaId = cosechaId;
        Cantidad = cantidad;
        PrecioKg = precio;
    }

    [ObservableProperty]
    public partial string CosechaId { get; set; }

    [ObservableProperty]
    public partial string Cantidad { get; set; }

    [ObservableProperty]
    public partial string PrecioKg { get; set; }

    public Cosecha? Cosecha => _venta.BuscarCosecha(CosechaId);

    public double CantidadKg => double.TryParse(Cantidad.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public decimal Precio => decimal.TryParse(PrecioKg.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'),
        NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public decimal Total => (decimal)CantidadKg * Precio;

    public string TotalTexto => TextosVentas.Dinero(Total);

    public double Disponible => Cosecha is { } c ? _venta.Disponible(c) : 0;

    public string? ErrorCosecha => Cosecha is null ? "Selecciona una cosecha." : null;

    public string? ErrorCantidad => CantidadKg <= 0 ? "Ingresa la cantidad en kg."
        : Cosecha is { } c && _venta.CantidadPedida(c.Id) > Disponible ? $"Supera el disponible de esta cosecha ({TextosVentas.Kg(Disponible)})." : null;

    public string? ErrorPrecio => Precio <= 0 ? "Ingresa el precio por kg." : null;

    public bool EsValida => ErrorCosecha is null && ErrorCantidad is null && ErrorPrecio is null;

    public string? AyudaCosecha => Cosecha is { } c ? $"Cultivo: {InventarioCosechas.NormalizarNombre(c.Cultivo)} · Unidad productiva: {c.Unidad}" : null;

    public string? AyudaCantidad => Cosecha is not null ? $"Disponible {TextosVentas.Kg(Disponible)}" : null;

    partial void OnCosechaIdChanged(string value)
    {
        Cantidad = string.Empty;
        _venta.Recalcular();
    }

    partial void OnCantidadChanged(string value) => _venta.Recalcular();

    partial void OnPrecioKgChanged(string value) => _venta.Recalcular();

    public void Notificar()
    {
        OnPropertyChanged(nameof(Cosecha));
        OnPropertyChanged(nameof(TotalTexto));
        OnPropertyChanged(nameof(ErrorCosecha));
        OnPropertyChanged(nameof(ErrorCantidad));
        OnPropertyChanged(nameof(ErrorPrecio));
        OnPropertyChanged(nameof(AyudaCosecha));
        OnPropertyChanged(nameof(AyudaCantidad));
    }
}

/// <summary>
/// Nueva venta (NewSale de Ventas.tsx): cliente, fecha y hora, ubicación bloqueada con cultivo activo, estado "Pendiente de
/// pago" y las líneas de producto que descuentan los kg disponibles de cada cosecha. "Guardar y generar factura" y
/// "Guardar y registrar pago" abren el detalle de la venta.
/// </summary>
public sealed partial class NuevaVentaViewModel : PageViewModel
{
    private readonly IVentasService _ventasServicio;
    private readonly ICosechasService _cosechasServicio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private readonly IContextoCultivo _contexto;
    private readonly string _vendedor;
    private IReadOnlyList<Cosecha> _cosechas = [];
    private IReadOnlyList<Venta> _ventas = [];

    public NuevaVentaViewModel(
        IVentasService ventas, ICosechasService cosechas, ISessionService sesion, INavigationService navegacion,
        INotificador notificador, IContextoCultivo contexto)
        : base(PageCatalog.Obtener(PageKey.NuevaVenta))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _ventasServicio = ventas;
        _cosechasServicio = cosechas;
        _navegacion = navegacion;
        _notificador = notificador;
        _contexto = contexto;
        _vendedor = sesion.SesionActual?.Usuario.NombreCompleto ?? string.Empty;
    }

    public ContextoCultivo? Cultivo => _contexto.Actual;

    public string SubloteCultivo => Cultivo?.SubloteNombre ?? "Sin sublote";

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> Clientes { get; private set; } = [];

    /// <summary>Cosechas con kg disponibles: "Producto · Unidad · Fecha · N kg disponibles".</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> CosechasDisponibles { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorCliente))]
    public partial string? ClienteId { get; set; }

    public string? ErrorCliente => string.IsNullOrEmpty(ClienteId) ? "Selecciona el cliente." : null;

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial string Hora { get; set; } = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);

    public ObservableCollection<LineaBorrador> Lineas { get; } = [];

    [ObservableProperty]
    public partial string Total { get; private set; } = TextosVentas.Dinero(0);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarFacturaCommand), nameof(GuardarPagoCommand))]
    public partial bool EsValida { get; private set; }

    partial void OnClienteIdChanged(string? value) => Recalcular();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var clientes = await _ventasServicio.ObtenerClientesAsync(cancellationToken);
        _ventas = await _ventasServicio.ObtenerVentasAsync(cancellationToken);
        _cosechas = (await _cosechasServicio.ObtenerCosechasAsync(cancellationToken))
            .Where(c => Cultivo is null || c.CultivoId == Cultivo.CultivoId).ToList();
        Clientes = clientes.Select(c => new KeyValuePair<string, string>(c.Id, c.Nombre)).ToList();
        CosechasDisponibles = _cosechas.Where(c => Disponible(c) > 0)
            .Select(c => new KeyValuePair<string, string>(c.Id,
                $"{InventarioCosechas.NormalizarNombre(c.Cultivo)} · {c.Unidad} · {TextosVentas.Fecha(c.Fecha)} · {TextosVentas.Kg(Disponible(c))} disponibles"))
            .ToList();
        ClienteId = clientes.FirstOrDefault(c => c.Nombre == "Restaurante El Fogón")?.Id;

        // Líneas de ejemplo del prototipo: tomate chonto y pepino si tienen kg disponibles.
        Lineas.Clear();
        var disponibles = _cosechas.Where(c => Disponible(c) > 0).ToList();
        if (disponibles.FirstOrDefault(c => c.Cultivo.Equals("tomate chonto", StringComparison.OrdinalIgnoreCase)) is { } tomate)
        {
            Lineas.Add(new LineaBorrador(this, tomate.Id, "40", "4200"));
        }

        if (disponibles.FirstOrDefault(c => c.Cultivo.Equals("pepino", StringComparison.OrdinalIgnoreCase)) is { } pepino)
        {
            Lineas.Add(new LineaBorrador(this, pepino.Id, "20", "2500"));
        }

        if (Lineas.Count == 0)
        {
            Lineas.Add(new LineaBorrador(this));
        }

        Recalcular();
    }

    public Cosecha? BuscarCosecha(string id) => _cosechas.FirstOrDefault(c => c.Id == id);

    public double Disponible(Cosecha cosecha) => InventarioCosechas.KgDisponibles(cosecha, _ventas);

    /// <summary>Kg pedidos de una cosecha sumando todas las líneas.</summary>
    public double CantidadPedida(string cosechaId) => Lineas.Where(l => l.CosechaId == cosechaId).Sum(l => l.CantidadKg);

    public void Recalcular()
    {
        foreach (var linea in Lineas)
        {
            linea.Notificar();
        }

        Total = TextosVentas.Dinero(Lineas.Sum(l => l.Total));
        EsValida = !string.IsNullOrEmpty(ClienteId) && Lineas.Count > 0 && Lineas.All(l => l.EsValida);
    }

    [RelayCommand]
    private void AgregarLinea()
    {
        Lineas.Add(new LineaBorrador(this));
        Recalcular();
    }

    [RelayCommand]
    private void QuitarLinea(LineaBorrador? linea)
    {
        if (linea is not null)
        {
            Lineas.Remove(linea);
            Recalcular();
        }
    }

    /// <summary>"¿No está? Registrar cliente": abre la pestaña Clientes.</summary>
    [RelayCommand]
    private void RegistrarCliente() => _navegacion.NavegarA(PageKey.Ventas, PestanaVentas.Clientes);

    [RelayCommand]
    private void Cancelar() => _navegacion.NavegarA(PageKey.Ventas);

    [RelayCommand(CanExecute = nameof(EsValida))]
    private Task GuardarFacturaAsync() => GuardarAsync(registrarPago: false);

    [RelayCommand(CanExecute = nameof(EsValida))]
    private Task GuardarPagoAsync() => GuardarAsync(registrarPago: true);

    private async Task GuardarAsync(bool registrarPago)
    {
        if (!EsValida)
        {
            return;
        }

        var cliente = Clientes.First(c => c.Key == ClienteId);
        var secuencia = Math.Max(123, _ventas.Select(v => int.TryParse(v.Factura[^6..], out var n) ? n : 0).DefaultIfEmpty(0).Max()) + 1;
        var lineas = Lineas.Select(l =>
        {
            var cosecha = l.Cosecha!;
            var nombre = InventarioCosechas.NormalizarNombre(cosecha.Cultivo);
            var calidad = cosecha.Calidad switch
            {
                CalidadCosecha.Excelente => "Primera",
                CalidadCosecha.Buena => "Segunda",
                _ => "Tercera",
            };
            return new LineaVenta(cosecha.Id, nombre, cosecha.Id, nombre, cosecha.Unidad, calidad, l.CantidadKg, l.Precio, 0);
        }).ToList();
        var cantidad = lineas.Sum(l => l.Cantidad);
        var total = lineas.Sum(l => l.Total);
        var hora = TimeOnly.TryParseExact(Hora, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var h) ? h : TimeOnly.MinValue;
        var fecha = DateOnly.FromDateTime(Fecha ?? DateTime.Today);
        var primera = Lineas[0].Cosecha!;
        var venta = new Venta(
            $"v-{secuencia}", $"AGS-{secuencia:D6}", lineas[0].LoteId, lineas[0].Ubicacion, string.Join(", ", lineas.Select(l => l.Producto)),
            cantidad, "kg", Math.Round(total / (decimal)Math.Max(1, cantidad)), total, cliente.Value, cliente.Key, fecha, fecha.ToDateTime(hora),
            _vendedor, EstadoVenta.PendientePago, lineas, total, 0, 0, 0, 0, [],
            UnidadId: Cultivo?.UnidadId ?? primera.UnidadId,
            LoteId: Cultivo?.LoteId,
            SubloteId: Cultivo?.SubloteId,
            CultivoId: Cultivo?.CultivoId ?? primera.CultivoId);
        // El servidor asigna el id y el número de factura definitivos.
        var guardada = await _ventasServicio.GuardarVentaAsync(venta);
        _notificador.Mostrar("Venta registrada correctamente");
        _navegacion.NavegarA(PageKey.DetalleVenta, new AbrirVenta(guardada.Id, registrarPago));
    }
}

/// <summary>Parámetro para abrir el detalle de una venta; con <see cref="EnfocarPago"/> se resalta "Registrar pago".</summary>
public sealed record AbrirVenta(string VentaId, bool EnfocarPago = false);
