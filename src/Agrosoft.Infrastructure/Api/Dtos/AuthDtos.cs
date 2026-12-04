using System.Text.Json.Serialization;
using System.Text.Json;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs del módulo de autenticación del backend NestJS (identidad/usuarios: AuthController y LoginUseCase).
// Contrato documentado en docs/api/autenticacion.md.

/// <summary>Cuerpo de POST /auth/login (LoginDto del backend).</summary>
public sealed record LoginRequestDto(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("password")] string Password)
{
    public override string ToString() => $"LoginRequestDto {{ Email = {Email} }}";
}

/// <summary>Respuesta exitosa de POST /auth/login.</summary>
public sealed record LoginResponseDto(
    [property: JsonPropertyName("token")] string? Token,
    [property: JsonPropertyName("usuario")] UsuarioDto? Usuario)
{
    /// <summary>Evita que el token aparezca en registros o en el depurador.</summary>
    public override string ToString() => $"LoginResponseDto {{ Usuario = {Usuario?.Correo} }}";
}

/// <summary>Datos públicos del usuario que devuelve el backend al iniciar sesión.</summary>
public sealed record UsuarioDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("apellido")] string? Apellido,
    [property: JsonPropertyName("correo")] string? Correo,
    [property: JsonPropertyName("identificacion"), JsonConverter(typeof(StringOrNumberConverter))] string? Identificacion,
    [property: JsonPropertyName("telefono"), JsonConverter(typeof(StringOrNumberConverter))] string? Telefono,
    [property: JsonPropertyName("rol")] string? Rol,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("fotoPerfil")] string? FotoPerfil = null)
{
    /// <summary>La foto (base64) no se muestra en registros ni en el depurador.</summary>
    public override string ToString() => $"UsuarioDto {{ Id = {Id}, Correo = {Correo}, Rol = {Rol}, Estado = {Estado} }}";
}

/// <summary>Cuerpo de error estándar de NestJS ({ statusCode, message, error }).</summary>
/// <remarks>"message" puede ser un texto o una lista de textos (errores de ValidationPipe).</remarks>
public sealed record ErrorApiDto(
    [property: JsonPropertyName("statusCode")] int? StatusCode,
    [property: JsonPropertyName("message")] JsonElement? Message)
{
    /// <summary>Primer mensaje legible del error, o null si no hay ninguno.</summary>
    public string? PrimerMensaje() => Message switch
    {
        { ValueKind: JsonValueKind.String } texto => texto.GetString(),
        { ValueKind: JsonValueKind.Array } lista => lista.EnumerateArray()
            .Where(e => e.ValueKind == JsonValueKind.String)
            .Select(e => e.GetString())
            .FirstOrDefault(),
        _ => null,
    };
}

/// <summary>Cuerpo de POST /auth/register (CreateUsuarioDto). Los nulos no se envían.</summary>
public sealed record RegistroRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido")] string Apellido,
    [property: JsonPropertyName("identificacion")] string Identificacion,
    [property: JsonPropertyName("correo")] string Correo,
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("telefono")] string? Telefono,
    [property: JsonPropertyName("rol")] string Rol,
    [property: JsonPropertyName("programaFormacion")] string? ProgramaFormacion,
    [property: JsonPropertyName("idFicha")] int? IdFicha,
    [property: JsonPropertyName("fotoPerfil")] string? FotoPerfil)
{
    /// <summary>Evita que la contraseña o la foto aparezcan en registros o en el depurador.</summary>
    public override string ToString() => $"RegistroRequestDto {{ Correo = {Correo}, Rol = {Rol} }}";
}

/// <summary>Cuerpo de POST /auth/verificar-correo.</summary>
public sealed record VerificarCorreoRequestDto(
    [property: JsonPropertyName("correo")] string Correo,
    [property: JsonPropertyName("codigo")] string Codigo);

/// <summary>Cuerpo de POST /auth/reenviar-codigo.</summary>
public sealed record CorreoRequestDto([property: JsonPropertyName("correo")] string Correo);

/// <summary>Cuerpo de POST /auth/forgot-password (SolicitarRecuperacionDto).</summary>
public sealed record EmailRequestDto([property: JsonPropertyName("email")] string Email);

/// <summary>Cuerpo de POST /auth/reset-password-codigo (RestablecerConCodigoDto).</summary>
public sealed record RestablecerConCodigoRequestDto(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("codigo")] string Codigo,
    [property: JsonPropertyName("passwordNueva")] string PasswordNueva);
