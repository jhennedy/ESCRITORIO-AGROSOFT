using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>
/// Plantillas biométricas de las personas que se registran desde la app (no son las 5 del modelo de Teachable Machine).
/// Cada plantilla son varias muestras de «embeddings» (vectores numéricos) por rostro, postura o voz; no se guarda
/// ninguna foto ni audio.
/// </summary>
public interface IPlantillasBiometricas
{
    /// <summary>Guarda (o reemplaza) las muestras de una forma biométrica de la persona.</summary>
    void Guardar(string persona, string nombre, ModoBiometrico modo, float[][] muestras);

    /// <summary>Todas las plantillas como JSON para la página de reconocimiento: {persona:{nombre,muestras:{rostro:[[..]]}}}.</summary>
    string ObtenerJson();

    bool Tiene(string persona, ModoBiometrico modo);

    void Eliminar(string persona);
}

/// <summary>Guarda las plantillas cifradas con DPAPI en %LocalAppData%\Agrosoft\plantillas-biometricas.dat.</summary>
public sealed class PlantillasBiometricasDpapi : IPlantillasBiometricas
{
    private static readonly byte[] Entropia = "Agrosoft.PlantillasBiometricas.v1"u8.ToArray();
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);
    private readonly string _ruta;
    private readonly Lock _candado = new();

    public PlantillasBiometricasDpapi(string? ruta = null)
    {
        _ruta = ruta ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Agrosoft", "plantillas-biometricas.dat");
    }

    public void Guardar(string persona, string nombre, ModoBiometrico modo, float[][] muestras)
    {
        ArgumentNullException.ThrowIfNull(muestras);
        lock (_candado)
        {
            var todas = Leer();
            var clave = Clave(persona);
            var actual = todas.GetValueOrDefault(clave);
            var muestrasPersona = actual?.Muestras ?? [];
            muestrasPersona[Llave(modo)] = muestras;
            todas[clave] = new PlantillaPersona(string.IsNullOrWhiteSpace(nombre) ? persona : nombre.Trim(), muestrasPersona);
            Escribir(todas);
        }
    }

    public string ObtenerJson()
    {
        lock (_candado)
        {
            return JsonSerializer.Serialize(Leer(), Opciones);
        }
    }

    public bool Tiene(string persona, ModoBiometrico modo)
    {
        lock (_candado)
        {
            return Leer().TryGetValue(Clave(persona), out var p) && p.Muestras.ContainsKey(Llave(modo));
        }
    }

    public void Eliminar(string persona)
    {
        lock (_candado)
        {
            var todas = Leer();
            if (todas.Remove(Clave(persona)))
            {
                Escribir(todas);
            }
        }
    }

    /// <summary>Nombre de la forma biométrica en el JSON (el mismo que usa reconocimiento.js).</summary>
    internal static string Llave(ModoBiometrico modo) => modo.ToString().ToLowerInvariant();

    private static string Clave(string persona) => persona.Trim().ToLowerInvariant();

    private Dictionary<string, PlantillaPersona> Leer()
    {
        try
        {
            if (!File.Exists(_ruta))
            {
                return [];
            }

            var json = ProtectedData.Unprotect(File.ReadAllBytes(_ruta), Entropia, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, PlantillaPersona>>(json, Opciones) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            // Archivo dañado o de otro usuario de Windows: se ignora y se vuelve a crear al guardar.
            return [];
        }
    }

    private void Escribir(Dictionary<string, PlantillaPersona> todas)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_ruta)!);
        if (todas.Count == 0)
        {
            File.Delete(_ruta);
            return;
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(todas, Opciones);
        File.WriteAllBytes(_ruta, ProtectedData.Protect(json, Entropia, DataProtectionScope.CurrentUser));
    }

    private sealed record PlantillaPersona(string Nombre, Dictionary<string, float[][]> Muestras);
}
