using Agrosoft.Core.Auth;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>Recuperación SIMULADA del prototipo: no envía correos; el escritorio muestra el enlace de prueba.</summary>
public sealed class DemoRecuperacionContrasenaService : IRecuperacionContrasenaService
{
    public bool EsSimulado => true;

    public Task SolicitarEnlaceAsync(string correo, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>No se usa en la simulación: la contraseña nueva se escribe tras el enlace de prueba.</summary>
    public Task RestablecerConCodigoAsync(string correo, string codigo, string contrasenaNueva, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
