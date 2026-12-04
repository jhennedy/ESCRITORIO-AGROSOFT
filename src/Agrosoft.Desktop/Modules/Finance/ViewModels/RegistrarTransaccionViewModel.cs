using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Finance;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Finance.ViewModels;

/// <summary>
/// Registrar transacción (RegistrarTransaccion.tsx): tipo Ingreso / Egreso, categoría, monto, fecha y hora,
/// descripción y relación opcional con una actividad, un insumo o una venta. Se guarda como transacción manual.
/// </summary>
public sealed partial class RegistrarTransaccionViewModel : PageViewModel
{
    private readonly IFinanzasService _servicio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;

    public RegistrarTransaccionViewModel(IFinanzasService servicio, ISessionService sesion, INavigationService navegacion, INotificador notificador)
        : base(PageCatalog.Obtener(PageKey.RegistrarTransaccion))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _servicio = servicio;
        _navegacion = navegacion;
        _notificador = notificador;
        RegistradoPor = sesion.SesionActual?.Usuario.NombreCompleto ?? "Usuario actual";
    }

    public string RegistradoPor { get; }

    public IReadOnlyList<string> Categorias { get; } =
        ["Mantenimiento", "Transporte", "Otros ingresos", "Mano de obra y labores", "Control fitosanitario", "Compra de insumos", "Venta de cosecha"];

    [ObservableProperty]
    public partial IReadOnlyList<string> Actividades { get; private set; } = OpcionesFinanzas.Prototipo.Actividades;

    [ObservableProperty]
    public partial IReadOnlyList<string> Insumos { get; private set; } = OpcionesFinanzas.Prototipo.Insumos;

    [ObservableProperty]
    public partial IReadOnlyList<string> Ventas { get; private set; } = OpcionesFinanzas.Prototipo.Ventas;

    /// <summary>Las listas para relacionar la transacción salen del servicio (en modo API, del servidor).</summary>
    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var opciones = await _servicio.ObtenerOpcionesAsync(cancellationToken);
        Actividades = opciones.Actividades;
        Insumos = opciones.Insumos;
        Ventas = opciones.Ventas;
    }

    [ObservableProperty]
    public partial TipoTransaccion Tipo { get; set; } = TipoTransaccion.Egreso;

    [ObservableProperty]
    public partial string Categoria { get; set; } = "Mantenimiento";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorMonto))]
    public partial string Monto { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; } = new DateTime(2026, 11, 9);

    [ObservableProperty]
    public partial string Hora { get; set; } = "17:30";

    [ObservableProperty]
    public partial string Descripcion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Actividad { get; set; } = "Ninguna";

    [ObservableProperty]
    public partial string Insumo { get; set; } = "Ninguno";

    [ObservableProperty]
    public partial string Venta { get; set; } = "Ninguna";

    [ObservableProperty]
    public partial bool Intentado { get; private set; }

    public string? ErrorMonto => Intentado && LeerMonto() is not > 0 ? "Ingresa un monto válido." : null;

    [ObservableProperty]
    public partial string? ErrorFecha { get; private set; }

    [RelayCommand]
    private void ElegirTipo(TipoTransaccion tipo) => Tipo = tipo;

    [RelayCommand]
    private void IrA(PageKey pagina) => _navegacion.NavegarA(pagina);

    [RelayCommand]
    private void Cancelar() => _navegacion.NavegarA(PageKey.Finanzas);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        Intentado = true;
        OnPropertyChanged(nameof(ErrorMonto));
        var hora = TimeOnly.TryParseExact(Hora, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var h) ? h : (TimeOnly?)null;
        ErrorFecha = Fecha is null || hora is null ? "Ingresa la fecha y la hora (HH:mm)." : null;
        if (LeerMonto() is not { } monto || monto <= 0 || ErrorFecha is not null)
        {
            return;
        }

        var relacionado = Actividad != "Ninguna" ? Actividad : Insumo != "Ninguno" ? Insumo : Venta != "Ninguna" ? Venta : "—";
        await _servicio.RegistrarTransaccionAsync(new TransaccionFinanciera(
            string.Empty, Fecha!.Value.Date + hora!.Value.ToTimeSpan(), Tipo, Categoria,
            string.IsNullOrWhiteSpace(Descripcion) ? Categoria : Descripcion.Trim(), monto, "manual", relacionado, RegistradoPor));
        _notificador.Mostrar("Transacción registrada");
        _navegacion.NavegarA(PageKey.Finanzas);
    }

    /// <summary>"45.000" o "45000,50" en pesos colombianos.</summary>
    private decimal? LeerMonto() =>
        decimal.TryParse(Monto.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var valor)
            ? valor
            : null;
}
