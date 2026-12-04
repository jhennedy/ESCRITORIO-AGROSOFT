
namespace Agrosoft.Core.Auth;

/// <summary>Mantiene en memoria la sesión del usuario autenticado.</summary>
public interface ISessionService
{
    SesionUsuario? SesionActual { get; }

    bool EstaAutenticado { get; }

    /// <summary>Se dispara al iniciar o cerrar sesión.</summary>
    event EventHandler? SesionCambiada;

    void Iniciar(SesionUsuario sesion);

    void Finalizar();

    /// <summary>Se dispara cuando cambian los datos del usuario de la sesión (Mi Perfil).</summary>
    event EventHandler? UsuarioActualizado;

    /// <summary>Reemplaza los datos del usuario sin cerrar la sesión.</summary>
    void ActualizarUsuario(Users.Usuario usuario);
}
