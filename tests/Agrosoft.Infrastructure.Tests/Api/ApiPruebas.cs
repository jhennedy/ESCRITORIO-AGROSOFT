using System.Net;
using System.Text;
using Agrosoft.Core.Auth;
using Agrosoft.Infrastructure.Api;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Infrastructure.Tests.Api;

/// <summary>Solicitud registrada por <see cref="ApiFalsa"/>.</summary>
internal sealed record SolicitudRegistrada(HttpMethod Metodo, string Ruta, string? Cuerpo, string? Autorizacion);

/// <summary>
/// API NestJS de prueba: responde por "MÉTODO ruta" y guarda cada solicitud (con su cuerpo) para verificarla.
/// </summary>
internal sealed class ApiFalsa : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _rutas = new(StringComparer.Ordinal);

    public List<SolicitudRegistrada> Solicitudes { get; } = [];

    public ApiFalsa Responder(string metodoYRuta, HttpStatusCode estado, string json = "{}")
    {
        _rutas[metodoYRuta] = () => new HttpResponseMessage(estado) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        return this;
    }

    public ApiFalsa Lanzar(string metodoYRuta, Exception excepcion)
    {
        _rutas[metodoYRuta] = () => throw excepcion;
        return this;
    }

    public IApiClient Cliente(ISessionService sesion) =>
        new ApiClient(new Fabrica(this), sesion, NullLogger<ApiClient>.Instance);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ruta = request.RequestUri!.AbsolutePath.TrimStart('/');
        var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Solicitudes.Add(new SolicitudRegistrada(request.Method, ruta, cuerpo, request.Headers.Authorization?.ToString()));

        return _rutas.TryGetValue($"{request.Method.Method} {ruta}", out var responder)
            ? responder()
            : new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent($$"""{"statusCode":404,"message":"Cannot {{request.Method.Method}} /{{ruta}}"}""", Encoding.UTF8, "application/json"),
            };
    }

    private sealed class Fabrica(HttpMessageHandler manejador) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal(ApiEndpoints.NombreCliente, name);
            return new HttpClient(manejador, disposeHandler: false) { BaseAddress = new Uri("http://api.prueba/") };
        }
    }
}
