using Agrosoft.Core.Auth;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Solicitudes de cuenta SIMULADAS en memoria: rechaza los correos de los usuarios de prueba y los ya solicitados.
/// No crea credenciales reales; se reemplazará por el endpoint de registro de la API.
/// </summary>
public sealed class DemoRegistroCuentasService : IRegistroCuentasService
{
    private readonly Lock _candado = new();
    private readonly List<SolicitudRegistro> _solicitudes = [];

    public IReadOnlyList<SolicitudRegistro> Solicitudes
    {
        get
        {
            lock (_candado)
            {
                return _solicitudes.ToList();
            }
        }
    }

    public Task<bool> RegistrarAsync(SolicitudRegistro solicitud, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        lock (_candado)
        {
            var existe = MockUsuarios.Todos.Any(u => string.Equals(u.Correo, solicitud.Correo, StringComparison.OrdinalIgnoreCase))
                || _solicitudes.Any(s => string.Equals(s.Correo, solicitud.Correo, StringComparison.OrdinalIgnoreCase));
            if (existe)
            {
                return Task.FromResult(false);
            }

            _solicitudes.Add(solicitud);
            return Task.FromResult(true);
        }
    }
}
