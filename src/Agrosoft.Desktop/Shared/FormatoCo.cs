using System.Globalization;

namespace Agrosoft.Desktop.Shared;

/// <summary>
/// Formatos de número, moneda y fecha del prototipo (toLocaleString('es-CO') y formatDate):
/// miles con punto, decimales con coma, moneda "$ 412.500,00" y fechas dd/MM/aaaa.
/// </summary>
public static class FormatoCo
{
    public static CultureInfo Cultura { get; } = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>Número con separador de miles y entre <paramref name="minDecimales"/> y <paramref name="maxDecimales"/> decimales.</summary>
    public static string Numero(double valor, int minDecimales = 0, int maxDecimales = 3)
    {
        var formato = "#,##0" + (maxDecimales > 0
            ? "." + new string('0', minDecimales) + new string('#', Math.Max(0, maxDecimales - minDecimales))
            : string.Empty);
        return valor.ToString(formato, Cultura);
    }

    /// <summary>Moneda COP con dos decimales: "$ 412.500,00".</summary>
    public static string Moneda(decimal valor) => "$ " + valor.ToString("N2", Cultura);

    /// <summary>Moneda COP redondeada sin decimales: "$ 289.000" (money de Finanzas.tsx).</summary>
    public static string MonedaEntera(decimal valor) => "$ " + Math.Round(valor).ToString("N0", Cultura);

    public static string Fecha(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string FechaIso(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Hora(TimeOnly hora) => hora.ToString("HH:mm", CultureInfo.InvariantCulture);
}
