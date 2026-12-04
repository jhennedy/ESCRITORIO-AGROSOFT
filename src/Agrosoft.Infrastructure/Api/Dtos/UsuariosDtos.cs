using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de la gestión de usuarios y programas de formación del backend NestJS.
// Contrato verificado contra GestionUsuariosService.vista(), CreateUsuarioDto, ActualizarUsuarioAdminDto,
// ProgramasFormacionController.vista() y Create/UpdateProgramaFormacionDto. Ver docs/api/usuarios.md.

/// <summary>Usuario tal como lo devuelven GET /usuarios y PATCH /usuarios/:id (nunca incluye la contraseña).</summary>
public sealed record UsuarioGestionDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("apellido")] string? Apellido,
    [property: JsonPropertyName("correo")] string? Correo,
    [property: JsonPropertyName("telefono"), JsonConverter(typeof(StringOrNumberConverter))] string? Telefono,
    [property: JsonPropertyName("identificacion"), JsonConverter(typeof(StringOrNumberConverter))] string? Identificacion,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("rol")] string? Rol,
    [property: JsonPropertyName("programaFormacion")] string? ProgramaFormacion,
    [property: JsonPropertyName("programaLabel")] string? ProgramaLabel,
    [property: JsonPropertyName("idFicha"), JsonConverter(typeof(StringOrNumberConverter))] string? IdFicha,
    [property: JsonPropertyName("ultimoIngreso")] DateTimeOffset? UltimoIngreso);

/// <summary>Cuerpo de POST /usuarios. Los nulos no se envían.</summary>
public sealed record CrearUsuarioRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido")] string Apellido,
    [property: JsonPropertyName("identificacion")] string Identificacion,
    [property: JsonPropertyName("correo")] string Correo,
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("telefono")] string? Telefono,
    [property: JsonPropertyName("rol")] string Rol,
    [property: JsonPropertyName("programaFormacion")] string? ProgramaFormacion,
    [property: JsonPropertyName("idFicha")] int? IdFicha)
{
    /// <summary>Evita que la contraseña aparezca en registros o en el depurador.</summary>
    public override string ToString() => $"CrearUsuarioRequestDto {{ Correo = {Correo}, Rol = {Rol} }}";
}

/// <summary>
/// Respuesta de POST /usuarios: solo se lee el id. El backend devuelve la entidad completa (incluido el hash de la
/// contraseña, ver diagnóstico S2); el escritorio la descarta sin conservarla.
/// </summary>
public sealed record IdDto([property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id);

/// <summary>Cuerpo de PATCH /usuarios/:id (campos de administrador). Los nulos no se envían.</summary>
public sealed record ActualizarUsuarioRequestDto(
    [property: JsonPropertyName("nombre")] string? Nombre = null,
    [property: JsonPropertyName("apellido")] string? Apellido = null,
    [property: JsonPropertyName("telefono")] string? Telefono = null,
    [property: JsonPropertyName("identificacion")] string? Identificacion = null,
    [property: JsonPropertyName("correo")] string? Correo = null,
    [property: JsonPropertyName("rol")] string? Rol = null,
    [property: JsonPropertyName("estado")] string? Estado = null);

/// <summary>Programa de formación de GET /programas-formacion.</summary>
public sealed record ProgramaFormacionDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("numeroFicha"), JsonConverter(typeof(StringOrNumberConverter))] string? NumeroFicha,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("nombreLabel")] string? NombreLabel,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("fechaInicio")] string? FechaInicio,
    [property: JsonPropertyName("fechaFin")] string? FechaFin,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("aprendices")] int? Aprendices);

/// <summary>Cuerpo de POST y PATCH /programas-formacion.</summary>
public sealed record GuardarProgramaRequestDto(
    [property: JsonPropertyName("numeroFicha")] string NumeroFicha,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("fechaInicio")] string FechaInicio,
    [property: JsonPropertyName("fechaFin")] string FechaFin,
    [property: JsonPropertyName("estado")] string Estado,
    [property: JsonPropertyName("cantidadAprendices")] int CantidadAprendices);

/// <summary>Opción de un catálogo ({ value, label }), p. ej. GET /programas-formacion/opciones.</summary>
public sealed record OpcionDto(
    [property: JsonPropertyName("value")] string? Value,
    [property: JsonPropertyName("label")] string? Label);

/// <summary>
/// Cuerpo de PATCH /usuarios/:id desde «Mi Perfil»: solo los campos propios (nombre, apellido, teléfono, foto).
/// Los nulos no se envían; <see cref="FotoPerfil"/> se envía aparte (ver <see cref="QuitarFotoRequestDto"/>).
/// </summary>
public sealed record PerfilPropioRequestDto(
    [property: JsonPropertyName("nombre")] string? Nombre = null,
    [property: JsonPropertyName("apellido")] string? Apellido = null,
    [property: JsonPropertyName("telefono")] string? Telefono = null,
    [property: JsonPropertyName("fotoPerfil")] string? FotoPerfil = null)
{
    public override string ToString() => $"PerfilPropioRequestDto {{ Nombre = {Nombre}, Apellido = {Apellido} }}";
}

/// <summary>Cuerpo de PATCH /usuarios/:id para quitar la foto: envía "fotoPerfil": null de forma explícita.</summary>
public sealed record QuitarFotoRequestDto
{
    [JsonPropertyName("fotoPerfil")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? FotoPerfil => null;
}

/// <summary>Cuerpo de PATCH /usuarios/:id con el correo nuevo (el servidor solo lo admite del administrador).</summary>
public sealed record CambiarCorreoRequestDto([property: JsonPropertyName("correo")] string Correo);

/// <summary>Cuerpo de PATCH /usuarios/me/password (CambiarPasswordDto).</summary>
public sealed record CambiarContrasenaRequestDto(
    [property: JsonPropertyName("passwordActual")] string PasswordActual,
    [property: JsonPropertyName("passwordNueva")] string PasswordNueva)
{
    /// <summary>Evita que las contraseñas aparezcan en registros o en el depurador.</summary>
    public override string ToString() => "CambiarContrasenaRequestDto { *** }";
}
