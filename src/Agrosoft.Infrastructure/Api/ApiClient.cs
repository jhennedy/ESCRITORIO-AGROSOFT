using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Api.Dtos;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Infrastructure.Api;

/// <summary>
/// Cliente HTTP reutilizable para la API NestJS. Todos los servicios reales lo usan: así la URL base, el token,
/// la serialización JSON, los tiempos de espera y la traducción de errores viven en un solo lugar.
/// </summary>
/// <remarks>
/// Cualquier fallo se convierte en <see cref="ServicioDatosException"/> con un mensaje comprensible.
/// La cancelación pedida por quien llama se respeta y se propaga como <see cref="OperationCanceledException"/>.
/// </remarks>
public interface IApiClient
{
    Task<T> GetAsync<T>(string ruta, CancellationToken cancellationToken = default);

    Task<T> PostAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default);

    Task<T> PatchAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default);

    Task<T> PutAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default);

    /// <summary>Envía la solicitud y descarta el cuerpo de la respuesta (p. ej. DELETE o PATCH sin datos de vuelta).</summary>
    Task EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IApiClient"/>
public sealed partial class ApiClient(
    IHttpClientFactory httpClientFactory,
    ISessionService sessionService,
    ILogger<ApiClient> logger) : IApiClient
{
    /// <summary>JSON de la API: camelCase, números desde texto y sin enviar campos nulos (el backend usa forbidNonWhitelisted).</summary>
    public static JsonSerializerOptions OpcionesJson { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public Task<T> GetAsync<T>(string ruta, CancellationToken cancellationToken = default) =>
        EnviarConRespuestaAsync<T>(HttpMethod.Get, ruta, null, cancellationToken);

    public Task<T> PostAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default) =>
        EnviarConRespuestaAsync<T>(HttpMethod.Post, ruta, cuerpo, cancellationToken);

    public Task<T> PatchAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default) =>
        EnviarConRespuestaAsync<T>(HttpMethod.Patch, ruta, cuerpo, cancellationToken);

    public Task<T> PutAsync<T>(string ruta, object? cuerpo, CancellationToken cancellationToken = default) =>
        EnviarConRespuestaAsync<T>(HttpMethod.Put, ruta, cuerpo, cancellationToken);

    public async Task EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null, CancellationToken cancellationToken = default)
    {
        using var respuesta = await EnviarCrudoAsync(metodo, ruta, cuerpo, cancellationToken);
    }

    private async Task<T> EnviarConRespuestaAsync<T>(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken cancellationToken)
    {
        using var respuesta = await EnviarCrudoAsync(metodo, ruta, cuerpo, cancellationToken);
        try
        {
            var valor = await respuesta.Content.ReadFromJsonAsync<T>(OpcionesJson, cancellationToken);
            return valor ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            LogRespuestaInvalida(logger, metodo.Method, ruta, ex);
            throw new ServicioDatosException(ErroresDatos.RespuestaInvalida, ex);
        }
    }

    // Sin ConfigureAwait(false) a propósito: las llamadas nacen en la interfaz y, si la sesión vence (401),
    // el cierre de sesión debe ocurrir en el hilo de la interfaz para volver a la pantalla de inicio.
    private async Task<HttpResponseMessage> EnviarCrudoAsync(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken cancellationToken)
    {
        var cliente = httpClientFactory.CreateClient(ApiEndpoints.NombreCliente);
        using var solicitud = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null)
        {
            solicitud.Content = JsonContent.Create(cuerpo, cuerpo.GetType(), options: OpcionesJson);
        }

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await cliente.SendAsync(solicitud, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            // HttpClient.Timeout agotado (no lo canceló quien llama).
            LogFalloComunicacion(logger, metodo.Method, ruta, ex);
            throw new ServicioDatosException(ErroresDatos.TiempoAgotado, ex);
        }
        catch (HttpRequestException ex)
        {
            LogFalloComunicacion(logger, metodo.Method, ruta, ex);
            throw new ServicioDatosException(ErroresDatos.SinConexion, ex);
        }

        if (respuesta.IsSuccessStatusCode)
        {
            return respuesta;
        }

        using (respuesta)
        {
            LogRespuestaNoExitosa(logger, metodo.Method, ruta, (int)respuesta.StatusCode);
            var mensaje = await LeerMensajeErrorAsync(respuesta, cancellationToken);
            var error = MapearError(respuesta.StatusCode, mensaje);

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized && sessionService.EstaAutenticado)
            {
                // Token vencido o revocado: se descarta la sesión y la ventana vuelve al inicio de sesión.
                sessionService.Finalizar();
            }

            throw new ServicioDatosException(error);
        }
    }

    /// <summary>
    /// Traduce un código HTTP y el "message" de NestJS a un error para el usuario. Los mensajes propios del backend
    /// (validaciones, conflictos, reglas de negocio) se muestran tal cual porque ya están en español.
    /// </summary>
    internal static Error MapearError(HttpStatusCode estado, string? mensajeServidor)
    {
        var tieneMensaje = !string.IsNullOrWhiteSpace(mensajeServidor);
        return estado switch
        {
            HttpStatusCode.Unauthorized => ErroresDatos.SesionVencida,
            HttpStatusCode.Forbidden => tieneMensaje ? new Error(ErroresDatos.SinPermiso.Codigo, mensajeServidor!) : ErroresDatos.SinPermiso,

            // "Cannot GET /ruta" = la ruta no existe en esta versión del backend.
            HttpStatusCode.NotFound when tieneMensaje && mensajeServidor!.StartsWith("Cannot ", StringComparison.Ordinal) => ErroresDatos.FuncionNoDisponible,
            HttpStatusCode.NotFound => tieneMensaje ? new Error(ErroresDatos.NoEncontrado.Codigo, mensajeServidor!) : ErroresDatos.NoEncontrado,
            HttpStatusCode.MethodNotAllowed => ErroresDatos.FuncionNoDisponible,
            HttpStatusCode.Conflict => tieneMensaje ? new Error(ErroresDatos.Conflicto.Codigo, mensajeServidor!) : ErroresDatos.Conflicto,
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => tieneMensaje ? ErroresDatos.Invalido(mensajeServidor!) : ErroresDatos.DatosInvalidos,
            // 429 «Espera 60 segundos…» y 503 «No pudimos enviar el correo…» llegan con mensaje propio de NestJS.
            HttpStatusCode.TooManyRequests => tieneMensaje ? ErroresDatos.Invalido(mensajeServidor!) : ErroresDatos.Desconocido,
            HttpStatusCode.ServiceUnavailable when tieneMensaje => ErroresDatos.Invalido(mensajeServidor!),
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => ErroresDatos.TiempoAgotado,
            HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable => ErroresDatos.SinConexion,
            >= HttpStatusCode.InternalServerError => ErroresDatos.ErrorServidor,
            _ => ErroresDatos.Desconocido,
        };
    }

    private static async Task<string?> LeerMensajeErrorAsync(HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        try
        {
            var error = await respuesta.Content.ReadFromJsonAsync<ErrorApiDto>(OpcionesJson, cancellationToken);
            return error?.PrimerMensaje();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // El cuerpo no es JSON (por ejemplo, la página de error de un proxy): se usa solo el código HTTP.
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "La API respondió {CodigoHttp} a {Metodo} {Ruta}.")]
    private static partial void LogRespuestaNoExitosa(ILogger logger, string metodo, string ruta, int codigoHttp);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fallo de comunicación con la API en {Metodo} {Ruta}.")]
    private static partial void LogFalloComunicacion(ILogger logger, string metodo, string ruta, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Respuesta JSON no válida de la API en {Metodo} {Ruta}.")]
    private static partial void LogRespuestaInvalida(ILogger logger, string metodo, string ruta, Exception exception);
}
