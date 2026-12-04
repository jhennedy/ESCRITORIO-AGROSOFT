using Agrosoft.Core.Dashboard;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Shared;
using Agrosoft.Desktop.Navigation.Models;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels.Aprendiz;

/// <summary>
/// Dashboard del APRENDIZ (DashboardAprendiz de Dashboard.tsx): indicadores, tareas del día y alertas de sensores.
/// </summary>
public sealed class DashboardAprendizViewModel
{
    public DashboardAprendizViewModel(ResumenAprendiz resumen)
    {
        ArgumentNullException.ThrowIfNull(resumen);
        Kpis =
        [
            new("Mis tareas pendientes", FormatoDashboard.Numero(resumen.TareasPendientes), "ClipboardList", PageKey.Calendario),
            new("Mis unidades", FormatoDashboard.Numero(resumen.Unidades), "Sprout", PageKey.Unidades),
            new("Incidencias registradas", FormatoDashboard.Numero(resumen.IncidenciasRegistradas), "TriangleAlert", PageKey.Incidencias),
        ];
        Tareas = resumen.TareasDeHoy
            .Select(t => new TareaItem(
                t.Titulo,
                $"{t.Unidad} · {FormatoDashboard.Fecha(t.Fecha)} {FormatoDashboard.Hora(t.Hora)}",
                FormatoDashboard.Prioridad(t.Prioridad).ToUpperInvariant(),
                t.Prioridad == PrioridadTarea.Alta))
            .ToList();
        Alertas = resumen.AlertasSensores
            .Select(a => new AlertaItem(
                a.Nombre,
                $"{FormatoDashboard.Numero(a.Valor)} {a.UnidadMedida} · {a.Unidad}",
                EstiloDe(a)))
            .ToList();
        EsDemostracion = resumen.EsDemostracion;
    }

    public IReadOnlyList<KpiItem> Kpis { get; }

    public IReadOnlyList<TareaItem> Tareas { get; }

    public IReadOnlyList<AlertaItem> Alertas { get; }

    public bool EsDemostracion { get; }

    /// <summary>
    /// Igual que el prototipo: la humedad del suelo se resalta en azul (informativa); el resto según su estado.
    /// </summary>
    internal static EstiloAlerta EstiloDe(AlertaSensor alerta) =>
        alerta.Tipo.Equals("Humedad del Suelo", StringComparison.OrdinalIgnoreCase)
            ? EstiloAlerta.Informativa
            : alerta.Estado switch
            {
                EstadoSensor.Critico => EstiloAlerta.Critica,
                EstadoSensor.Advertencia => EstiloAlerta.Advertencia,
                _ => EstiloAlerta.Neutra,
            };
}

/// <summary>Fila de "Mis Tareas de Hoy".</summary>
public sealed record TareaItem(string Titulo, string Detalle, string Prioridad, bool EsPrioridadAlta);

/// <summary>Colores de la tarjeta de alerta de sensor.</summary>
public enum EstiloAlerta
{
    Neutra,
    Informativa,
    Advertencia,
    Critica,
}

/// <summary>Tarjeta de "Alertas de Sensores".</summary>
public sealed record AlertaItem(string Nombre, string Detalle, EstiloAlerta Estilo);
