using Agrosoft.Core.Auth;
using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Session;

/// <summary>Sesión en memoria. El token nunca se escribe en disco.</summary>
public sealed class SessionService : ISessionService
{
    private readonly Lock _candado = new();
    private SesionUsuario? _sesion;

    public SesionUsuario? SesionActual
    {
        get
        {
            lock (_candado)
            {
                return _sesion;
            }
        }
    }

    public bool EstaAutenticado => SesionActual is not null;

    public event EventHandler? SesionCambiada;

    public void Iniciar(SesionUsuario sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        lock (_candado)
        {
            _sesion = sesion;
        }

        SesionCambiada?.Invoke(this, EventArgs.Empty);
    }

    public void Finalizar()
    {
        lock (_candado)
        {
            if (_sesion is null)
            {
                return;
            }

            _sesion = null;
        }

        SesionCambiada?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? UsuarioActualizado;

    public void ActualizarUsuario(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        lock (_candado)
        {
            if (_sesion is null)
            {
                return;
            }

            _sesion = _sesion with { Usuario = usuario };
        }

        UsuarioActualizado?.Invoke(this, EventArgs.Empty);
    }
}
