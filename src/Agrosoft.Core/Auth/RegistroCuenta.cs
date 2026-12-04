using System.Text.RegularExpressions;

namespace Agrosoft.Core.Auth;

/// <summary>Solicitud de cuenta del formulario "Crear cuenta" (onRegister de Login.tsx).</summary>
public sealed record SolicitudRegistro(
    string Nombre,
    string Apellido,
    string Correo,
    string Telefono,
    string Identificacion,
    string Rol,
    string? ProgramaFormacion,
    string? IdFicha,
    string? Foto);

/// <summary>
/// Registro público de cuentas («Crear cuenta» y «Verifica tu correo» de Login.tsx).
/// Simulado: el código es 123456 y la solicitud se registra al verificar (<see cref="RegistrarAsync"/>).
/// Real (API): «Crear cuenta» crea la cuenta pendiente y el servidor envía el código por correo
/// (<see cref="SolicitarCodigoAsync"/>); el servidor valida el código y activa la cuenta (<see cref="VerificarCodigoAsync"/>).
/// Los métodos reales lanzan <see cref="Common.ServicioDatosException"/> con el mensaje del servidor.
/// </summary>
public interface IRegistroCuentasService
{
    /// <summary>true: el código se comprueba en el escritorio (123456) y no se envían correos.</summary>
    bool EsSimulado => true;

    /// <summary>Simulado: registra la solicitud al verificar. Devuelve false si el correo ya está registrado.</summary>
    Task<bool> RegistrarAsync(SolicitudRegistro solicitud, CancellationToken cancellationToken = default);

    /// <summary>Real: crea la cuenta pendiente y pide al servidor que envíe el código de 6 caracteres.</summary>
    Task SolicitarCodigoAsync(SolicitudRegistro solicitud, string contrasena, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Real: valida el código; si es correcto, la cuenta queda activa.</summary>
    Task VerificarCodigoAsync(string correo, string codigo, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Real: pide un código nuevo (el servidor exige 60 segundos entre envíos).</summary>
    Task ReenviarCodigoAsync(string correo, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>Validaciones de registro y de nueva contraseña, con los mensajes de Login.tsx.</summary>
public static partial class RegistroValidator
{
    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex CorreoRegex();

    [GeneratedRegex(@"^\d{7,15}$")]
    private static partial Regex TelefonoRegex();

    [GeneratedRegex(@"^\d{5,15}$")]
    private static partial Regex DocumentoRegex();

    /// <summary>handleRegister: devuelve el primer error o null si los datos son válidos.</summary>
    public static string? ValidarRegistro(
        string nombre, string apellido, string correo, string telefono, string identificacion, string contrasena, string confirmacion)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return "El nombre es obligatorio.";
        }

        if (string.IsNullOrWhiteSpace(apellido))
        {
            return "El apellido es obligatorio.";
        }

        if (!CorreoRegex().IsMatch(correo ?? string.Empty))
        {
            return "El correo no tiene un formato válido.";
        }

        if (!string.IsNullOrEmpty(telefono) && !TelefonoRegex().IsMatch(SinEspacios(telefono)))
        {
            return "El teléfono solo debe contener dígitos (7–15 caracteres).";
        }

        if (!string.IsNullOrEmpty(identificacion) && !DocumentoRegex().IsMatch(SinEspacios(identificacion)))
        {
            return "La identificación solo debe contener dígitos (5–15 caracteres).";
        }

        return ValidarContrasena(contrasena, confirmacion);
    }

    /// <summary>Reglas de contraseña: 8 caracteres, una mayúscula, un número y confirmación igual.</summary>
    public static string? ValidarContrasena(string contrasena, string confirmacion)
    {
        contrasena ??= string.Empty;
        if (contrasena.Length < 8)
        {
            return "La contraseña debe tener al menos 8 caracteres.";
        }

        if (!contrasena.Any(char.IsAsciiLetterUpper))
        {
            return "La contraseña debe incluir al menos una letra mayúscula.";
        }

        if (!contrasena.Any(char.IsAsciiDigit))
        {
            return "La contraseña debe incluir al menos un número.";
        }

        return contrasena == confirmacion ? null : "Las contraseñas no coinciden.";
    }

    private static string SinEspacios(string texto) => Regex.Replace(texto, @"\s", string.Empty);
}
