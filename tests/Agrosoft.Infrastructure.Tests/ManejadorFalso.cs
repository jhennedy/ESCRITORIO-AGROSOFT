using System.Net;
using System.Text;

namespace Agrosoft.Infrastructure.Tests;

/// <summary>HttpMessageHandler de prueba que devuelve la respuesta que indique cada test.</summary>
internal sealed class ManejadorFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public HttpRequestMessage? UltimaSolicitud { get; private set; }

    public string? UltimoCuerpo { get; private set; }

    public static ManejadorFalso ConJson(HttpStatusCode estado, string json) =>
        new(_ => new HttpResponseMessage(estado) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UltimaSolicitud = request;
        UltimoCuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return responder(request);
    }
}
