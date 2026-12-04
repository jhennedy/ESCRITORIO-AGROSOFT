using System.Globalization;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Sensors;
using CommunityToolkit.Mvvm.ComponentModel;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Shared;
using Agrosoft.Desktop.Shared.Models;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels.Administrador;

/// <summary>
/// Dashboard del ADMINISTRADOR: panel de sensores (SensorDashboard.tsx del prototipo).
/// </summary>
public sealed partial class DashboardAdministradorViewModel : ObservableObject
{
    // Colores del prototipo (SensorDashboard.tsx).
    private const string ColorEnLinea = "#12A348";
    private const string ColorDesconectado = "#F59E0B";
    private const string ColorInactivo = "#9CA3AF";
    private const string ColorSobreMaximo = "#FF9238";
    private const string ColorBajoMinimo = "#15733E";

    /// <param name="variableSeleccionada">Variable que se veía en la gráfica antes del refresco, para conservarla.</param>
    public DashboardAdministradorViewModel(ResumenSensores resumen, string? variableSeleccionada = null)
    {
        ArgumentNullException.ThrowIfNull(resumen);

        Variables = resumen.Variables
            .Select(v => new VariableItem(v.Variable, v.Valor is { } valor ? FormatoDashboard.Lectura(valor) : "--", v.Unidad))
            .ToList();

        var conexion = resumen.Conexion;
        var enLinea = new SegmentoGrafico("En línea", conexion.EnLinea, ColorEnLinea);
        var desconectado = new SegmentoGrafico("Desconectado", conexion.Desconectados, ColorDesconectado);
        var inactivo = new SegmentoGrafico("Inactivo", conexion.Inactivos, ColorInactivo);
        SegmentosConexion = [enLinea, desconectado, inactivo];
        LeyendaConexion = [desconectado, enLinea, inactivo];
        TotalSensores = conexion.Total;

        SeriesAlertas = [new("Sobre máximo", ColorSobreMaximo), new("Bajo mínimo", ColorBajoMinimo)];
        LeyendaAlertas = [SeriesAlertas[1], SeriesAlertas[0]];
        CategoriasAlertas = resumen.AlertasPorLote
            .Select(a => new CategoriaGrafico(a.Lote, [a.SobreMaximo, a.BajoMinimo]))
            .ToList();

        Mediciones = resumen.Mediciones
            .Select(m => new MedicionItem(m.Sensor, m.Variable, m.Medicion, m.Limite,
                FormatoDashboard.Fecha(m.Fecha), FormatoDashboard.Hora(m.Hora), FormatoDashboard.Estado(m.Estado)))
            .ToList();
        Lecturas24h = (resumen.Lecturas24h ?? [])
            .Select(l => new LecturaItem(
                l.Variable,
                l.Sensor,
                Con(l.Actual, l.Unidad),
                Con(l.Minimo, l.Unidad),
                Con(l.Maximo, l.Unidad),
                $"{FormatoDashboard.Lectura(l.RangoMinimo)} – {Con(l.RangoMaximo, l.Unidad)}",
                l.Lecturas == 0 ? "Sin lecturas" : $"{l.FueraDeUmbral} de {l.Lecturas}",
                l.FueraDeUmbral > 0,
                (l.Recientes ?? []).Select(r => new PuntoHistorico(r.Fecha.ToString("HH:mm", CultureInfo.InvariantCulture), r.Valor)).ToList(),
                l.RangoMinimo,
                l.RangoMaximo,
                l.Unidad))
            .ToList();
        seleccionada = Lecturas24h.FirstOrDefault(l => l.Variable == variableSeleccionada) ?? Lecturas24h.FirstOrDefault();
        EsDemostracion = resumen.EsDemostracion;
    }

    private static string Con(double valor, string unidad) => $"{FormatoDashboard.Lectura(valor)} {unidad}".Trim();

    /// <summary>«Lecturas en tiempo real»: mínimo, máximo y lecturas fuera de umbral de las últimas 24 horas.</summary>
    public IReadOnlyList<LecturaItem> Lecturas24h { get; }

    public bool HayLecturas24h => Lecturas24h.Count > 0;

    /// <summary>Variable que se dibuja en la gráfica de «Lecturas en tiempo real».</summary>
    [ObservableProperty]
    private LecturaItem? seleccionada;

    /// <summary>Con datos reales y sin sensores conectados se explica por qué está vacío (en demostración queda como Figma).</summary>
    public bool MostrarSinLecturas => !HayLecturas24h && !EsDemostracion;

    public IReadOnlyList<VariableItem> Variables { get; }

    public IReadOnlyList<SegmentoGrafico> SegmentosConexion { get; }

    /// <summary>Mismo orden de la leyenda del prototipo: Desconectado, En línea, Inactivo.</summary>
    public IReadOnlyList<SegmentoGrafico> LeyendaConexion { get; }

    public int TotalSensores { get; }

    public IReadOnlyList<SerieGrafico> SeriesAlertas { get; }

    /// <summary>Mismo orden de la leyenda del prototipo: Bajo mínimo, Sobre máximo.</summary>
    public IReadOnlyList<SerieGrafico> LeyendaAlertas { get; }

    public IReadOnlyList<CategoriaGrafico> CategoriasAlertas { get; }

    public IReadOnlyList<MedicionItem> Mediciones { get; }

    public bool HayMediciones => Mediciones.Count > 0;

    public bool EsDemostracion { get; }
}

/// <summary>Último valor de una variable ambiental ("--" si aún no hay lecturas).</summary>
public sealed record VariableItem(string Nombre, string Valor, string Unidad);

/// <summary>Fila de «Lecturas en tiempo real».</summary>
public sealed record LecturaItem(
    string Variable,
    string Sensor,
    string Ahora,
    string Minimo,
    string Maximo,
    string Rango,
    string Fuera,
    bool HayFuera,
    IReadOnlyList<PuntoHistorico> Puntos,
    double RangoMinimo,
    double RangoMaximo,
    string Unidad)
{
    public bool HayPuntos => Puntos.Count > 0;
}

/// <summary>Fila del registro de mediciones.</summary>
public sealed record MedicionItem(string Sensor, string Variable, string Medicion, string Limite, string Fecha, string Hora, string Estado);
