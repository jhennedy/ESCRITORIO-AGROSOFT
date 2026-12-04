using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Finance.ViewModels;

/// <summary>Fila del detalle mensual.</summary>
public sealed record FilaMetaMensual(string Mes, string Ventas, string Acumulado, string Meta, string Avance);

/// <summary>
/// Metas de producción (MetasProduccion.tsx): 4 indicadores, barra de avance con la marca de lo esperado,
/// mensaje de estado, detalle mensual filtrable por unidad y año, y el formulario "Definir meta anual" (solo administrador).
/// </summary>
public sealed partial class MetasViewModel : PageViewModel
{
    private readonly IFinanzasService _servicio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private IReadOnlyList<MetaProduccion> _metas = [];

    public MetasViewModel(IFinanzasService servicio, ISessionService sesion, INavigationService navegacion, INotificador notificador)
        : base(PageCatalog.Obtener(PageKey.Metas))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _servicio = servicio;
        _navegacion = navegacion;
        _notificador = notificador;
        PuedeDefinir = sesion.SesionActual?.Usuario.Rol == Rol.Administrador;
    }

    public bool PuedeDefinir { get; }

    [ObservableProperty]
    public partial IReadOnlyList<string> Unidades { get; private set; } = OpcionesFinanzas.Prototipo.Unidades;

    public IReadOnlyList<int> Anios { get; } = [2026, 2025];

    [ObservableProperty]
    public partial string Unidad { get; set; } = "Pancoger";

    [ObservableProperty]
    public partial int Anio { get; set; } = 2026;

    [ObservableProperty]
    public partial string MetaUnidad { get; set; } = "Pancoger";

    [ObservableProperty]
    public partial string MetaAnio { get; set; } = "2026";

    [ObservableProperty]
    public partial string MetaMonto { get; set; } = "14.500.000";

    [ObservableProperty]
    public partial string? ErrorMeta { get; private set; }

    [ObservableProperty]
    public partial string TituloMeta { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string MetaAnual { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string NotaUnidad { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Acumulado { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Avance { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Esperado { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Falta { get; private set; } = string.Empty;

    /// <summary>Avance y esperado en fracción 0–1 para la barra de progreso.</summary>
    [ObservableProperty]
    public partial double FraccionAvance { get; private set; }

    [ObservableProperty]
    public partial double FraccionEsperado { get; private set; }

    [ObservableProperty]
    public partial bool VaBien { get; private set; }

    public string MensajeEstado => VaBien
        ? "Va por buen camino: el avance supera lo esperado a la fecha."
        : "Atención: el avance está por debajo de lo esperado a la fecha.";

    [ObservableProperty]
    public partial IReadOnlyList<FilaMetaMensual> Filas { get; private set; } = [];

    partial void OnUnidadChanged(string value) => Construir();

    partial void OnAnioChanged(int value) => Construir();

    partial void OnVaBienChanged(bool value) => OnPropertyChanged(nameof(MensajeEstado));

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _metas = await _servicio.ObtenerMetasAsync(cancellationToken);
        Unidades = (await _servicio.ObtenerOpcionesAsync(cancellationToken)).Unidades;
        if (Unidades.Count > 0 && !Unidades.Contains(MetaUnidad))
        {
            MetaUnidad = Unidades[0];
        }

        if (Unidades.Count > 0 && !Unidades.Contains(Unidad))
        {
            Unidad = Unidades[0]; // reconstruye
        }

        Construir();
    }

    [RelayCommand]
    private void IrA(PageKey pagina) => _navegacion.NavegarA(pagina);

    [RelayCommand]
    private async Task GuardarMetaAsync()
    {
        if (!PuedeDefinir)
        {
            return;
        }

        var monto = decimal.TryParse(MetaMonto.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'),
            NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m : 0;
        var anioValido = MetaAnio.Length == 4 && int.TryParse(MetaAnio, NumberStyles.None, CultureInfo.InvariantCulture, out var anio);
        ErrorMeta = !anioValido ? "El año debe tener 4 dígitos." : monto <= 0 ? "Ingresa la meta en pesos." : null;
        if (ErrorMeta is not null)
        {
            return;
        }

        var actual = MetaActual();
        var nueva = new MetaProduccion($"meta-{MetaUnidad.ToLowerInvariant()}-{MetaAnio}", MetaUnidad, int.Parse(MetaAnio, CultureInfo.InvariantCulture),
            monto, actual?.EsperadoFecha ?? 0, actual?.VentasMensuales ?? []);
        await _servicio.GuardarMetaAsync(nueva);
        _metas = await _servicio.ObtenerMetasAsync();
        Unidad = nueva.UnidadProductiva;
        Anio = nueva.Anio;
        Construir();
        _notificador.Mostrar("Meta anual guardada correctamente.");
    }

    /// <summary>La meta de la unidad y el año elegidos o, si no existe, la primera (como el prototipo).</summary>
    private MetaProduccion? MetaActual() =>
        _metas.FirstOrDefault(m => m.UnidadProductiva == Unidad && m.Anio == Anio) ?? _metas.FirstOrDefault();

    private void Construir()
    {
        if (MetaActual() is not { } meta)
        {
            return;
        }

        var acumulado = meta.VentasMensuales.Count > 0 ? meta.VentasMensuales[^1].Acumulado : 0;
        var avance = meta.MetaAnual > 0 ? (double)(acumulado / meta.MetaAnual) * 100 : 0;
        TituloMeta = $"Meta anual {meta.Anio}";
        MetaAnual = FormatoFinanzas.Dinero(meta.MetaAnual);
        NotaUnidad = $"Unidad {meta.UnidadProductiva}";
        Acumulado = FormatoFinanzas.Dinero(acumulado);
        Avance = FormatoFinanzas.Porcentaje(avance);
        Esperado = meta.EsperadoFecha.ToString("0.#", FormatoCo.Cultura) + " %";
        Falta = FormatoFinanzas.Dinero(Math.Max(0, meta.MetaAnual - acumulado));
        FraccionAvance = Math.Min(100, avance) / 100;
        FraccionEsperado = Math.Min(100, meta.EsperadoFecha) / 100;
        VaBien = avance >= meta.EsperadoFecha;
        Filas = meta.VentasMensuales.Select(v => new FilaMetaMensual(
            v.Mes, FormatoFinanzas.Dinero(v.Ventas), FormatoFinanzas.Dinero(v.Acumulado), FormatoFinanzas.Dinero(meta.MetaAnual),
            FormatoFinanzas.Porcentaje(v.Avance))).ToList();
    }
}
