using Agrosoft.Core.Dashboard;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels.Shared;
using Agrosoft.Desktop.Navigation.Models;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels.Tecnico;

/// <summary>
/// Dashboard del ENCARGADO TÉCNICO (DashboardProductor de Dashboard.tsx): 3 indicadores y cosechas recientes.
/// </summary>
public sealed class DashboardTecnicoViewModel
{
    public DashboardTecnicoViewModel(ResumenTecnico resumen)
    {
        ArgumentNullException.ThrowIfNull(resumen);
        Kpis =
        [
            new("Mis unidades", FormatoDashboard.Numero(resumen.Unidades), "Sprout", PageKey.Unidades),
            new("Actividades", FormatoDashboard.Numero(resumen.Actividades), "ClipboardList", PageKey.Actividades),
            new("Incidencias", FormatoDashboard.Numero(resumen.Incidencias), "TriangleAlert", PageKey.Incidencias),
        ];
        Cosechas = resumen.CosechasRecientes
            .Select(c => new CosechaItem(
                c.Cultivo,
                $"{c.Unidad} · {FormatoDashboard.Fecha(c.Fecha)}",
                $"{FormatoDashboard.Numero((double)c.Cantidad)} {c.UnidadMedida}"))
            .ToList();
        EsDemostracion = resumen.EsDemostracion;
    }

    public IReadOnlyList<KpiItem> Kpis { get; }

    public IReadOnlyList<CosechaItem> Cosechas { get; }

    public bool EsDemostracion { get; }
}

/// <summary>Fila de "Cosechas Recientes".</summary>
public sealed record CosechaItem(string Cultivo, string Detalle, string Cantidad);
