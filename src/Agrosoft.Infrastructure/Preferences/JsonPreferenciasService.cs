using System.Text.Json;
using Agrosoft.Core.Preferences;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Infrastructure.Preferences;

/// <summary>
/// Guarda preferencias no sensibles en %LOCALAPPDATA%\Agrosoft\preferencias.json.
/// Nunca almacena contraseñas ni tokens.
/// </summary>
public sealed partial class JsonPreferenciasService : IPreferenciasService
{
    private static readonly JsonSerializerOptions OpcionesJson = new() { WriteIndented = true };
    private readonly string _rutaArchivo;
    private readonly ILogger<JsonPreferenciasService> _logger;

    public JsonPreferenciasService(ILogger<JsonPreferenciasService> logger)
        : this(logger, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Agrosoft", "preferencias.json"))
    {
    }

    internal JsonPreferenciasService(ILogger<JsonPreferenciasService> logger, string rutaArchivo)
    {
        _logger = logger;
        _rutaArchivo = rutaArchivo;
    }

    public string? ObtenerCorreoRecordado() => Leer().CorreoRecordado;

    public void GuardarCorreoRecordado(string? correo)
    {
        var datos = Leer() with { CorreoRecordado = string.IsNullOrWhiteSpace(correo) ? null : correo.Trim() };
        Escribir(datos);
    }

    private DatosPreferencias Leer()
    {
        try
        {
            if (!File.Exists(_rutaArchivo))
            {
                return new DatosPreferencias();
            }

            return JsonSerializer.Deserialize<DatosPreferencias>(File.ReadAllText(_rutaArchivo)) ?? new DatosPreferencias();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Las preferencias no son críticas: si el archivo está dañado se usan valores por defecto.
            LogErrorPreferencias(_logger, ex);
            return new DatosPreferencias();
        }
    }

    private void Escribir(DatosPreferencias datos)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_rutaArchivo)!);
            File.WriteAllText(_rutaArchivo, JsonSerializer.Serialize(datos, OpcionesJson));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogErrorPreferencias(_logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudieron leer o guardar las preferencias locales.")]
    private static partial void LogErrorPreferencias(ILogger logger, Exception exception);

    private sealed record DatosPreferencias(string? CorreoRecordado = null);
}
