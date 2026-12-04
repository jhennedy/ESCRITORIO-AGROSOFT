
namespace Agrosoft.Core.Users;

/// <summary>Usuario autenticado de Agrosoft. <see cref="Foto"/>: data URL de la foto de perfil (la API la devuelve al iniciar sesión).</summary>
public sealed record Usuario(
    string Id,
    string Nombre,
    string Apellido,
    string Correo,
    string Identificacion,
    string Telefono,
    Rol Rol,
    EstadoUsuario Estado,
    string? ProgramaFormacion = null,
    string? IdFicha = null,
    string? Foto = null)
{
    public string NombreCompleto => $"{Nombre} {Apellido}".Trim();

    /// <summary>Iniciales para el avatar (por ejemplo "CM" para Carlos Mendoza).</summary>
    public string Iniciales => $"{Inicial(Nombre)}{Inicial(Apellido)}";

    private static string Inicial(string texto) =>
        string.IsNullOrWhiteSpace(texto) ? string.Empty : char.ToUpperInvariant(texto.Trim()[0]).ToString();
}
