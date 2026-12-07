using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Agrosoft.Core.Auth;

namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>
/// Accesos guardados para el ingreso biométrico en ESTE equipo: relaciona la persona reconocida por el modelo
/// (p. ej. «Maicol Laverde») con las credenciales con las que inició sesión la primera vez.
/// </summary>
public interface IAccesosBiometricos
{
    CredencialesLogin? Obtener(string personaReconocida);

    void Guardar(string personaReconocida, CredencialesLogin credenciales);

    void Eliminar(string personaReconocida);
}

/// <summary>
/// Guarda los accesos cifrados con DPAPI (Windows) en %LocalAppData%\Agrosoft\accesos-biometricos.dat.
/// Solo el mismo usuario de Windows en el mismo equipo puede descifrarlos; copiado a otro PC no sirve.
/// </summary>
public sealed class AccesosBiometricosDpapi : IAccesosBiometricos
{
    private static readonly byte[] Entropia = "Agrosoft.IngresoBiometrico.v1"u8.ToArray();
    private readonly string _ruta;
    private readonly Lock _candado = new();

    public AccesosBiometricosDpapi(string? ruta = null)
    {
        _ruta = ruta ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Agrosoft", "accesos-biometricos.dat");
    }

    public CredencialesLogin? Obtener(string personaReconocida)
    {
        lock (_candado)
        {
            return Leer().TryGetValue(Clave(personaReconocida), out var acceso)
                ? new CredencialesLogin(acceso.Correo, acceso.Contrasena)
                : null;
        }
    }

    public void Guardar(string personaReconocida, CredencialesLogin credenciales)
    {
        ArgumentNullException.ThrowIfNull(credenciales);
        lock (_candado)
        {
            var accesos = Leer();
            accesos[Clave(personaReconocida)] = new Acceso(credenciales.Correo, credenciales.Contrasena);
            Escribir(accesos);
        }
    }

    public void Eliminar(string personaReconocida)
    {
        lock (_candado)
        {
            var accesos = Leer();
            if (accesos.Remove(Clave(personaReconocida)))
            {
                Escribir(accesos);
            }
        }
    }

    private static string Clave(string persona) => persona.Trim().ToUpperInvariant();

    private Dictionary<string, Acceso> Leer()
    {
        try
        {
            if (!File.Exists(_ruta))
            {
                return [];
            }

            var json = ProtectedData.Unprotect(File.ReadAllBytes(_ruta), Entropia, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, Acceso>>(json) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            // Archivo dañado o de otro usuario de Windows: se ignora y se vuelve a crear al guardar.
            return [];
        }
    }

    private void Escribir(Dictionary<string, Acceso> accesos)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_ruta)!);
        if (accesos.Count == 0)
        {
            File.Delete(_ruta);
            return;
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(accesos);
        File.WriteAllBytes(_ruta, ProtectedData.Protect(json, Entropia, DataProtectionScope.CurrentUser));
    }

    private sealed record Acceso(string Correo, string Contrasena);
}
