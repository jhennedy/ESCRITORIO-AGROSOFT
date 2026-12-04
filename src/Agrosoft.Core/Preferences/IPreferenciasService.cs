namespace Agrosoft.Core.Preferences;

/// <summary>
/// Preferencias locales del usuario. Solo guarda datos no sensibles (nunca contraseñas ni tokens).
/// </summary>
public interface IPreferenciasService
{
    /// <summary>Correo recordado con la opción "Recordarme", o null.</summary>
    string? ObtenerCorreoRecordado();

    /// <summary>Guarda el correo, o lo elimina si se pasa null.</summary>
    void GuardarCorreoRecordado(string? correo);
}
