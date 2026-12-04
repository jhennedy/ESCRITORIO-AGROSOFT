using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Usuarios ficticios tomados de los datos de ejemplo del prototipo (mock.ts).
/// SOLO PARA DESARROLLO. No contienen contraseñas: la contraseña de desarrollo
/// se define en appsettings.json (Auth:Mock:ContrasenaDesarrollo).
/// </summary>
public static class MockUsuarios
{
    public static IReadOnlyList<Usuario> Todos { get; } =
    [
        new("1", "Carlos", "Mendoza", "admin@agrosoft.co", "1023456789", "3101234567", Rol.Administrador, EstadoUsuario.Activo),
        new("2", "Laura", "Gómez", "tecnico@agrosoft.co", "1087654321", "3209876543", Rol.Tecnico, EstadoUsuario.Activo),
        new("3", "Andrés", "Torres", "aprendiz@agrosoft.co", "1145678901", "3154567890", Rol.Aprendiz, EstadoUsuario.Activo,
            ProgramaFormacion: "Análisis y desarrollo de software"),
        new("6", "Sandra", "López", "sandra.l@agrosoft.co", "1078901234", "3127890123", Rol.Tecnico, EstadoUsuario.Inactivo),
    ];
}
