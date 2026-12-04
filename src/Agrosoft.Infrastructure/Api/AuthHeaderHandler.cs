using System.Net.Http.Headers;
using Agrosoft.Core.Auth;

namespace Agrosoft.Infrastructure.Api;

/// <summary>Agrega el token Bearer de la sesión activa a cada solicitud hacia la API.</summary>
public sealed class AuthHeaderHandler(ISessionService sessionService) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = sessionService.SesionActual?.TokenAcceso;
        if (!string.IsNullOrWhiteSpace(token) && request.Headers.Authorization is null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
