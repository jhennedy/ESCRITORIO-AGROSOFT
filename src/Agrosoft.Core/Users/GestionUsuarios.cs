namespace Agrosoft.Core.Users;

/// <summary>Usuario de la tabla de gestión, con su último ingreso (User de mock.ts).</summary>
public sealed record UsuarioRegistrado(Usuario Usuario, string UltimoAcceso);

/// <summary>Tipo de programa de formación.</summary>
public static class NivelesFormacion
{
    public static IReadOnlyList<string> Todos { get; } = ["Técnico", "Tecnólogo", "Especialización"];
}

/// <summary>Programa de formación SENA (Programa de Formacion.tsx).</summary>
public sealed record ProgramaFormacion(
    string Id,
    string Nombre,
    string NumeroFicha,
    string Nivel,
    bool EnEjecucion,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    int Aprendices);

/// <summary>Gestión de usuarios y programas de formación (solo administrador).</summary>
public interface IUsuariosService
{
    Task<IReadOnlyList<UsuarioRegistrado>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default);

    /// <summary>Crea (Id vacío) o actualiza un usuario.</summary>
    Task<UsuarioRegistrado> GuardarUsuarioAsync(Usuario usuario, CancellationToken cancellationToken = default);

    /// <summary>
    /// Crea un usuario con su contraseña temporal (la API la exige y la guarda cifrada con bcrypt;
    /// el escritorio nunca la conserva).
    /// </summary>
    Task<UsuarioRegistrado> CrearUsuarioAsync(Usuario usuario, string contrasenaTemporal, CancellationToken cancellationToken = default);

    /// <summary>Programas que se pueden asignar a un usuario: nombre visible → número de ficha.</summary>
    Task<IReadOnlyList<KeyValuePair<string, string>>> ObtenerOpcionesProgramaAsync(CancellationToken cancellationToken = default);

    Task CambiarEstadoAsync(string usuarioId, EstadoUsuario estado, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProgramaFormacion>> ObtenerProgramasAsync(CancellationToken cancellationToken = default);

    Task<ProgramaFormacion> GuardarProgramaAsync(ProgramaFormacion programa, CancellationToken cancellationToken = default);

    Task EliminarProgramaAsync(string programaId, CancellationToken cancellationToken = default);
}
