using Agrosoft.Core.Reports;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Reports.ViewModels;

/// <summary>Tarjeta de selección del tipo de reporte.</summary>
public sealed record OpcionReporte(TipoReporte Tipo, string Titulo, string Descripcion);

/// <summary>Fila de la tabla del reporte con el tono del estado ya resuelto.</summary>
public sealed record FilaVistaReporte(FilaReporte Fila, int Columnas)
{
    public IReadOnlyList<CeldaReporte> Celdas { get; } = Fila.Celdas.Select((texto, i) => new CeldaReporte(
        texto, i > 1, i == Fila.Celdas.Count - 1 && Fila.Tono != TonoReporte.Ninguno ? Fila.Tono : TonoReporte.Ninguno,
        Fila.EsTotal, i == Columnas - 3 || i == Columnas - 2)).ToList();
}

/// <summary>Celda: numérica (alineada a la derecha), destacada en verde (penúltimas columnas) o con insignia de estado.</summary>
public sealed record CeldaReporte(string Texto, bool EsNumero, TonoReporte Tono, bool EsTotal, bool Destacada)
{
    public bool EsInsignia => Tono != TonoReporte.Ninguno;

    public Shared.Controls.EstiloInsignia Insignia => Tono switch
    {
        TonoReporte.Advertencia => new(Texto, "#FEF3C7", "#92400E"),
        TonoReporte.Peligro => new(Texto, "#FEE2E2", "#B91C1C"),
        _ => new(Texto, "#E6F0E8", "#2D6A3E"),
    };
}

/// <summary>Contenido del reporte listo para la vista previa y para el "papel" del PDF.</summary>
public sealed record ContenidoReporte(DefinicionReporte Definicion, string Encabezado, IReadOnlyList<FilaVistaReporte> Filas)
{
    /// <summary>Encabezados en mayúsculas; desde la tercera columna son numéricos (alineados a la derecha).</summary>
    public IReadOnlyList<CeldaReporte> Encabezados { get; } = Definicion.Columnas
        .Select((c, i) => new CeldaReporte(c.ToUpper(System.Globalization.CultureInfo.CurrentCulture), i > 1, TonoReporte.Ninguno, false, false)).ToList();

    /// <summary>Hoja del PDF (.reports-content.is-print): tabla sin ancho mínimo y letra más pequeña para que quepa en A4.</summary>
    public bool Impresion { get; init; }
}

/// <summary>
/// Reportes (Reportes.tsx): tipo de reporte, fecha de inicio y fin y unidad productiva con validación, vista previa
/// (cargando, sin datos o reporte) y "Descargar PDF", que abre la vista previa del PDF con páginas, imprimir y descargar.
/// Administrador y encargado técnico.
/// </summary>
public sealed partial class ReportesViewModel : PageViewModel
{
    public const string Todas = "todas";

    private readonly IReportesService _servicio;
    private readonly IDialogService _dialogos;
    private CancellationTokenSource? _carga;

    public ReportesViewModel(IReportesService servicio, IDialogService dialogos)
        : base(PageCatalog.Obtener(PageKey.Reportes))
    {
        _servicio = servicio;
        _dialogos = dialogos;
    }

    public static IReadOnlyList<OpcionReporte> Opciones { get; } =
    [
        new(TipoReporte.Ventas, "Rendimiento de ventas", "Ingresos, costo, utilidad y margen de las cosechas vendidas, por cultivo."),
        new(TipoReporte.Produccion, "Rendimiento de producción", "Kg cosechados por cultivo y lote, con kg por hectárea y por planta."),
        new(TipoReporte.Inventario, "Inventario", "Stock, entradas, salidas y valor de los insumos, con alertas de stock mínimo."),
    ];

    /// <summary>«Todas las unidades» y las unidades productivas (se cargan al abrir la página).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> Unidades { get; private set; } = [new(Todas, "Todas las unidades")];

    [ObservableProperty]
    public partial TipoReporte Tipo { get; set; }

    [ObservableProperty]
    public partial DateTime? Inicio { get; set; } = new DateTime(2026, 10, 1);

    [ObservableProperty]
    public partial DateTime? Fin { get; set; } = new DateTime(2026, 11, 8);

    [ObservableProperty]
    public partial string? Unidad { get; set; } = Todas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDescargar))]
    [NotifyCanExecuteChangedFor(nameof(AbrirPdfCommand))]
    public partial bool Cargando { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinDatos))]
    public partial ContenidoReporte? Contenido { get; private set; }

    public bool SinDatos => !Cargando && Contenido is null;

    public string TextoDescargar => Cargando ? "Actualizando…" : "Descargar PDF";

    public string? ErrorInicio => Inicio is null ? "Selecciona la fecha de inicio." : Inicio > Fin ? "Debe ser anterior a la fecha final." : null;

    public string? ErrorFin => Fin is null ? "Selecciona la fecha final." : Inicio > Fin ? "Debe ser posterior a la fecha inicial." : null;

    public string? ErrorUnidad => string.IsNullOrEmpty(Unidad) ? "Selecciona una unidad." : null;

    public bool EsValido => ErrorInicio is null && ErrorFin is null && ErrorUnidad is null;

    partial void OnTipoChanged(TipoReporte value) => _ = ActualizarAsync();

    partial void OnInicioChanged(DateTime? value) => _ = ActualizarAsync();

    partial void OnFinChanged(DateTime? value) => _ = ActualizarAsync();

    partial void OnUnidadChanged(string? value) => _ = ActualizarAsync();

    partial void OnCargandoChanged(bool value) => OnPropertyChanged(nameof(SinDatos));

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var unidades = await _servicio.ObtenerUnidadesProductivasAsync(cancellationToken);
        Unidades = [new(Todas, "Todas las unidades"), .. unidades.Select(u => new KeyValuePair<string, string>(u, u))];
        await ActualizarAsync();
    }

    [RelayCommand]
    private void ElegirTipo(TipoReporte tipo) => Tipo = tipo;

    private bool PuedeAbrirPdf() => EsValido && !Cargando && Contenido is not null;

    [RelayCommand(CanExecute = nameof(PuedeAbrirPdf))]
    private void AbrirPdf()
    {
        if (Contenido is { } contenido)
        {
            _dialogos.Abrir(new VistaPdfViewModel(contenido, Tipo == TipoReporte.Inventario ? 2 : 1));
        }
    }

    /// <summary>Vuelve a generar la vista previa cada vez que cambia un filtro (useEffect del prototipo).</summary>
    public async Task ActualizarAsync()
    {
        OnPropertyChanged(nameof(ErrorInicio));
        OnPropertyChanged(nameof(ErrorFin));
        OnPropertyChanged(nameof(ErrorUnidad));
        OnPropertyChanged(nameof(EsValido));
        _carga?.Cancel();
        var carga = _carga = new CancellationTokenSource();
        Cargando = true;
        try
        {
            if (!EsValido)
            {
                Contenido = null;
                return;
            }

            var inicio = DateOnly.FromDateTime(Inicio!.Value);
            var fin = DateOnly.FromDateTime(Fin!.Value);
            var definicion = await _servicio.GenerarAsync(Tipo, inicio, fin, Unidad!, carga.Token);
            var unidad = Unidad == Todas ? "Todas las unidades productivas" : Unidad;
            Contenido = definicion is null ? null : new ContenidoReporte(
                definicion, $"{unidad} · Del {inicio:dd/MM/yyyy} al {fin:dd/MM/yyyy}",
                definicion.Filas.Select(f => new FilaVistaReporte(f, definicion.Columnas.Count)).ToList());
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(carga, _carga))
            {
                Cargando = false;
                AbrirPdfCommand.NotifyCanExecuteChanged();
            }
        }
    }
}

/// <summary>
/// Vista previa del PDF (reports-pdf-overlay): barra con páginas, Imprimir, Descargar y Cerrar, y la hoja A4 de 794 px.
/// En el inventario la tabla se reparte en 2 páginas de 3 filas. La descarga es SIMULADA (900 ms).
/// </summary>
public sealed partial class VistaPdfViewModel(ContenidoReporte contenido, int paginas) : DialogoViewModel
{
    public static TimeSpan RetardoDescarga { get; set; } = TimeSpan.FromMilliseconds(900);

    public override bool PantallaCompleta => true;

    public ContenidoReporte Contenido { get; } = contenido;

    public int Paginas { get; } = paginas;

    public bool VariasPaginas => Paginas > 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPagina), nameof(ContenidoPagina))]
    [NotifyCanExecuteChangedFor(nameof(PaginaAnteriorCommand), nameof(PaginaSiguienteCommand))]
    public partial int Pagina { get; private set; } = 1;

    public string TextoPagina => $"Página {Pagina} de {Paginas}";

    /// <summary>
    /// Contenido de la página actual en modo impresión: con más de 5 filas, la tabla se reparte de a 3 filas por página.
    /// </summary>
    public ContenidoReporte ContenidoPagina => Contenido.Filas.Count > 5
        ? Contenido with { Filas = Contenido.Filas.Skip((Pagina - 1) * 3).Take(3).ToList(), Impresion = true }
        : Contenido with { Impresion = true };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDescarga), nameof(Descargado))]
    public partial bool Descargando { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDescarga))]
    public partial bool Descargado { get; private set; }

    public string TextoDescarga => Descargado ? "PDF descargado ✓" : Descargando ? "Descargando…" : "Descargar";

    private bool HayAnterior() => Pagina > 1;

    private bool HaySiguiente() => Pagina < Paginas;

    [RelayCommand(CanExecute = nameof(HayAnterior))]
    private void PaginaAnterior() => Pagina--;

    [RelayCommand(CanExecute = nameof(HaySiguiente))]
    private void PaginaSiguiente() => Pagina++;

    [RelayCommand]
    private async Task DescargarAsync()
    {
        if (Descargando)
        {
            return;
        }

        Descargado = false;
        Descargando = true;
        await Task.Delay(RetardoDescarga);
        Descargando = false;
        Descargado = true;
    }
}
