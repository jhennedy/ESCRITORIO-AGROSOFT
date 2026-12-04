using System.Text.RegularExpressions;

namespace Agrosoft.Core.Auth;

/// <summary>
/// Validaciones del formulario de inicio de sesión, con las mismas reglas y mensajes del prototipo.
/// </summary>
public static partial class LoginValidator
{
    public const string MensajeCorreoRequerido = "Ingresa tu correo electrónico.";
    public const string MensajeContrasenaRequerida = "Ingresa tu contraseña.";
    public const string MensajeCorreoInvalido = "El formato del correo no es válido.";

    /// <summary>Devuelve el primer error de validación encontrado, o null si los datos son válidos.</summary>
    public static string? Validar(string? correo, string? contrasena)
    {
        if (string.IsNullOrWhiteSpace(correo))
        {
            return MensajeCorreoRequerido;
        }

        if (string.IsNullOrEmpty(contrasena))
        {
            return MensajeContrasenaRequerida;
        }

        return EsCorreoValido(correo.Trim()) ? null : MensajeCorreoInvalido;
    }

    public static bool EsCorreoValido(string correo) => CorreoRegex().IsMatch(correo);

    /// <summary>Normaliza el correo igual que el prototipo: sin espacios y en minúsculas.</summary>
    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.CultureInvariant)]
    private static partial Regex CorreoRegex();
}
