using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Users;

/// <summary>
/// Usuarios y programas SIMULADOS en memoria: MOCK_USERS de mock.ts y MOCK_PROGRAMAS de Formacion.tsx.
/// Se reemplazará por la API cuando el backend exponga la gestión de usuarios.
/// </summary>
public sealed class DemoUsuariosService : IUsuariosService
{
    private readonly Lock _candado = new();

    private readonly List<UsuarioRegistrado> _usuarios =
    [
        new(new("1", "Carlos", "Mendoza", "admin@agrosoft.co", "1023456789", "3101234567", Rol.Administrador, EstadoUsuario.Activo), "2026-08-10 08:45"),
        new(new("2", "Laura", "Gómez", "tecnico@agrosoft.co", "1087654321", "3209876543", Rol.Tecnico, EstadoUsuario.Activo), "2026-08-10 07:30"),
        new(new("3", "Andrés", "Torres", "aprendiz@agrosoft.co", "1145678901", "3154567890", Rol.Aprendiz, EstadoUsuario.Activo), "2026-08-09 16:15"),
        new(new("4", "Patricia", "Ruiz", "productor@agrosoft.co", "1056789012", "3006789012", Rol.Tecnico, EstadoUsuario.Activo), "2026-08-10 09:00"),
        new(new("5", "Diego", "Hernández", "diego.h@agrosoft.co", "1167890123", "3118901234", Rol.Aprendiz, EstadoUsuario.Activo), "2026-08-08 14:20"),
        new(new("6", "Sandra", "López", "sandra.l@agrosoft.co", "1078901234", "3127890123", Rol.Tecnico, EstadoUsuario.Inactivo), "2026-07-30 10:00"),
    ];

    private readonly List<ProgramaFormacion> _programas =
    [
        new("p1", "Tecnología en Gestión de Empresas Agropecuarias", "2854791", "Tecnólogo", true, new DateOnly(2026, 1, 15), new DateOnly(2027, 6, 30), 28),
        new("p2", "Técnico en Producción Agropecuaria", "2754320", "Técnico", true, new DateOnly(2025, 8, 1), new DateOnly(2026, 12, 15), 35),
        new("p3", "Especialización en Agricultura de Precisión", "2612891", "Especialización", false, new DateOnly(2024, 3, 1), new DateOnly(2025, 7, 30), 18),
        new("p4", "Técnico en Sistemas de Riego", "2498110", "Técnico", false, new DateOnly(2023, 2, 1), new DateOnly(2024, 6, 30), 0),
    ];

    public Task<IReadOnlyList<UsuarioRegistrado>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<UsuarioRegistrado>>(_usuarios.ToList());
        }
    }

    public Task<UsuarioRegistrado> GuardarUsuarioAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        lock (_candado)
        {
            var indice = _usuarios.FindIndex(u => u.Usuario.Id == usuario.Id);
            if (indice >= 0)
            {
                _usuarios[indice] = _usuarios[indice] with { Usuario = usuario };
                return Task.FromResult(_usuarios[indice]);
            }

            var nuevo = new UsuarioRegistrado(
                string.IsNullOrEmpty(usuario.Id) ? usuario with { Id = $"user-{Guid.NewGuid():N}"[..13] } : usuario, "Sin ingreso");
            _usuarios.Insert(0, nuevo);
            return Task.FromResult(nuevo);
        }
    }

    /// <summary>En la demostración la contraseña temporal se descarta: no hay cuentas reales.</summary>
    public Task<UsuarioRegistrado> CrearUsuarioAsync(Usuario usuario, string contrasenaTemporal, CancellationToken cancellationToken = default) =>
        GuardarUsuarioAsync(usuario with { Id = string.Empty }, cancellationToken);

    /// <summary>PROGRAMAS_FORMACION del formulario de usuario del prototipo.</summary>
    public Task<IReadOnlyList<KeyValuePair<string, string>>> ObtenerOpcionesProgramaAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<KeyValuePair<string, string>>>(
        [
            new("Tecnología en Gestión de Empresas Agropecuarias", "2854791"),
            new("Técnico en Producción Agropecuaria", "2754320"),
            new("Especialización en Agricultura de Precisión", "3301452"),
        ]);

    public Task CambiarEstadoAsync(string usuarioId, EstadoUsuario estado, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var indice = _usuarios.FindIndex(u => u.Usuario.Id == usuarioId);
            if (indice >= 0)
            {
                _usuarios[indice] = _usuarios[indice] with { Usuario = _usuarios[indice].Usuario with { Estado = estado } };
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ProgramaFormacion>> ObtenerProgramasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ProgramaFormacion>>(_programas.ToList());
        }
    }

    public Task<ProgramaFormacion> GuardarProgramaAsync(ProgramaFormacion programa, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programa);
        lock (_candado)
        {
            var indice = _programas.FindIndex(p => p.Id == programa.Id);
            if (indice >= 0)
            {
                _programas[indice] = programa;
                return Task.FromResult(programa);
            }

            if (string.IsNullOrEmpty(programa.Id))
            {
                programa = programa with { Id = $"p-{Guid.NewGuid():N}"[..10] };
            }

            _programas.Insert(0, programa);
            return Task.FromResult(programa);
        }
    }

    public Task EliminarProgramaAsync(string programaId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _programas.RemoveAll(p => p.Id == programaId);
        }

        return Task.CompletedTask;
    }
}
