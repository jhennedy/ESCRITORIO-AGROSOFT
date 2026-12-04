using System.Security.Cryptography;
using System.Text;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Autenticación SIMULADA para desarrollo y demostraciones de la interfaz.
/// </summary>
/// <remarks>
/// ADVERTENCIA: NO es un mecanismo de seguridad. Los usuarios son ficticios, la contraseña es un
/// valor de desarrollo compartido y no se emite ningún token. Nunca debe usarse en producción.
/// Se activa con "Auth:Proveedor": "Mock" en appsettings.json.
/// </remarks>
public sealed partial class MockAuthService : IAuthService
{
    private readonly ISessionService _sessionService;
    private readonly MockAuthOptions _opciones;
    private readonly ILogger<MockAuthService> _logger;

    public MockAuthService(ISessionService sessionService, IOptions<AuthOptions> opciones, ILogger<MockAuthService> logger)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _sessionService = sessionService;
        _opciones = opciones.Value.Mock;
        _logger = logger;
        LogModoSimulado(_logger);
    }

    public bool EsSimulado => true;

    public async Task<Result<SesionUsuario>> IniciarSesionAsync(
        CredencialesLogin credenciales,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credenciales);

        if (_opciones.RetardoSimuladoMs > 0)
        {
            await Task.Delay(_opciones.RetardoSimuladoMs, cancellationToken).ConfigureAwait(false);
        }

        if (string.IsNullOrEmpty(_opciones.ContrasenaDesarrollo))
        {
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.ConfiguracionInvalida);
        }

        var usuario = MockUsuarios.Todos.FirstOrDefault(u =>
            string.Equals(u.Correo, credenciales.Correo.Trim(), StringComparison.OrdinalIgnoreCase));

        // Igual que el prototipo: usuario inexistente, contraseña errónea o cuenta inactiva
        // devuelven el mismo mensaje para no revelar qué cuentas existen.
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo
            || !SonIguales(credenciales.Contrasena, _opciones.ContrasenaDesarrollo))
        {
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas);
        }

        var sesion = new SesionUsuario(usuario, TokenAcceso: null, ExpiraEn: null, EsSimulada: true);
        _sessionService.Iniciar(sesion);
        return Result<SesionUsuario>.Exito(sesion);
    }

    public Task CerrarSesionAsync(CancellationToken cancellationToken = default)
    {
        _sessionService.Finalizar();
        return Task.CompletedTask;
    }

    private static bool SonIguales(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Autenticación SIMULADA activa (Auth:Proveedor = Mock). Solo para desarrollo: no es un mecanismo seguro.")]
    private static partial void LogModoSimulado(ILogger logger);
}
