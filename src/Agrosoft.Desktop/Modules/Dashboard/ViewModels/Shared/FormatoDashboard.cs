using System.Globalization;
using Agrosoft.Core.Dashboard;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels.Shared;

/// <summary>Formatos de texto iguales a los del prototipo (fechas ISO y números sin separador de miles).</summary>
internal static class FormatoDashboard
{
    public static string Numero(double valor) => valor.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Lectura de sensor en las tarjetas: un decimal y miles con punto, como el resto de la app ("28,2", "25.629").</summary>
    public static string Lectura(double valor) => valor.ToString("#,0.#", CultureInfo.GetCultureInfo("es-CO"));

    public static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Hora(TimeOnly hora) => hora.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Prioridad(PrioridadTarea prioridad) => prioridad switch
    {
        PrioridadTarea.Alta => "Alta",
        PrioridadTarea.Media => "Media",
        _ => "Baja",
    };

    public static string Estado(EstadoSensor estado) => estado switch
    {
        EstadoSensor.Advertencia => "Advertencia",
        EstadoSensor.Critico => "Crítico",
        EstadoSensor.SinConexion => "Sin conexión",
        _ => "Normal",
    };
}
