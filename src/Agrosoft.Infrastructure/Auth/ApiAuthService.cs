using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using System.Text;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api.Dtos;
using Agrosoft.Infrastructure.Api;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Autenticación real contra la API NestJS (POST /auth/login) mediante HTTP.
/// </summary>
/// <remarks>Contrato documentado en docs/api/autenticacion.md.</remarks>
public sealed partial class ApiAuthService(
    IHttpClientFactory httpClientFactory,
    ISessionService sessionService,
    ILogger<ApiAuthService> logger) : IAuthService
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public bool EsSimulado => false;

    public async Task<Result<SesionUsuario>> IniciarSesionAsync(
        CredencialesLogin credenciales,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credenciales);

        try
        {
            var cliente = httpClientFactory.CreateClient(ApiEndpoints.NombreCliente);
            using var respuesta = await cliente.PostAsJsonAsync(
                ApiEndpoints.AuthLogin,
                new LoginRequestDto(credenciales.Correo, credenciales.Contrasena),
                OpcionesJson,
                cancellationToken).ConfigureAwait(false);

            if (!respuesta.IsSuccessStatusCode)
            {
                LogRespuestaNoExitosa(logger, (int)respuesta.StatusCode);
                var mensaje = await LeerMensajeErrorAsync(respuesta, cancellationToken).ConfigureAwait(false);
                return Result<SesionUsuario>.Fallo(MapearError(respuesta.StatusCode, mensaje));
            }

            var dto = await respuesta.Content
                .ReadFromJsonAsync<LoginResponseDto>(OpcionesJson, cancellationToken)
                .ConfigureAwait(false);

            return CrearSesion(dto);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            LogFalloComunicacion(logger, ex);
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.TiempoAgotado);
        }
        catch (HttpRequestException ex)
        {
            LogFalloComunicacion(logger, ex);
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.ServidorNoDisponible);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            LogFalloComunicacion(logger, ex);
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.RespuestaInvalida);
        }
    }

    public Task CerrarSesionAsync(CancellationToken cancellationToken = default)
    {
        // El backend usa JWT sin estado y no expone /auth/logout: basta con descartar el token local.
        sessionService.Finalizar();
        return Task.CompletedTask;
    }

    private Result<SesionUsuario> CrearSesion(LoginResponseDto? dto)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.Token) || !UsuarioMapper.TieneIdentidad(dto.Usuario))
        {
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.RespuestaInvalida);
        }

        if (!UsuarioMapper.TryMapear(dto.Usuario, out var usuario))
        {
            // Identidad válida pero sin un rol reconocido (el backend permite rolId nulo).
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.RolNoAsignado);
        }

        if (usuario.Estado != EstadoUsuario.Activo)
        {
            return Result<SesionUsuario>.Fallo(ErroresAutenticacion.CuentaInactiva);
        }

        var sesion = new SesionUsuario(usuario, dto.Token, LeerExpiracionJwt(dto.Token), EsSimulada: false);
        sessionService.Iniciar(sesion);
        return Result<SesionUsuario>.Exito(sesion);
    }

    /// <summary>
    /// Traduce la respuesta de error del backend. LoginUseCase responde 401 en todos los casos
    /// y los distingue solo por el texto: credenciales, correo sin verificar, pendiente de aprobación o cuenta inactiva.
    /// </summary>
    internal static Error MapearError(HttpStatusCode estado, string? mensajeServidor)
    {
        if (estado == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(mensajeServidor))
        {
            if (mensajeServidor.Contains("verificar", StringComparison.OrdinalIgnoreCase))
            {
                return ErroresAutenticacion.CorreoNoVerificado;
            }

            if (mensajeServidor.Contains("pendiente de aprobación", StringComparison.OrdinalIgnoreCase))
            {
                return ErroresAutenticacion.PendienteAprobacion;
            }

            if (mensajeServidor.Contains("inactiva", StringComparison.OrdinalIgnoreCase))
            {
                return ErroresAutenticacion.CuentaInactiva;
            }
        }

        return MapearEstadoHttp(estado);
    }

    internal static Error MapearEstadoHttp(HttpStatusCode estado) => estado switch
    {
        HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized => ErroresAutenticacion.CredencialesInvalidas,
        HttpStatusCode.Forbidden => ErroresAutenticacion.CuentaInactiva,
        HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed => ErroresAutenticacion.EndpointNoDisponible,
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => ErroresAutenticacion.TiempoAgotado,
        >= HttpStatusCode.InternalServerError => ErroresAutenticacion.ErrorServidor,
        _ => ErroresAutenticacion.Desconocido,
    };

    /// <summary>
    /// Lee el claim "exp" del JWT (segundos Unix) sin validar la firma: solo sirve para saber
    /// cuándo caduca la sesión en la interfaz. La validación del token la hace siempre la API.
    /// </summary>
    internal static DateTimeOffset? LeerExpiracionJwt(string token)
    {
        var partes = token.Split('.');
        if (partes.Length != 3)
        {
            return null;
        }

        try
        {
            var base64 = partes[1].Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
            using var documento = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(base64)));
            return documento.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var segundos)
                ? DateTimeOffset.FromUnixTimeSeconds(segundos)
                : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static async Task<string?> LeerMensajeErrorAsync(HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        try
        {
            var error = await respuesta.Content
                .ReadFromJsonAsync<ErrorApiDto>(OpcionesJson, cancellationToken)
                .ConfigureAwait(false);
            return error?.PrimerMensaje();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // El cuerpo no es JSON (por ejemplo, una página de error de un proxy): se usa solo el código HTTP.
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "La API respondió {CodigoHttp} al iniciar sesión.")]
    private static partial void LogRespuestaNoExitosa(ILogger logger, int codigoHttp);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fallo de comunicación con la API al iniciar sesión.")]
    private static partial void LogFalloComunicacion(ILogger logger, Exception exception);
}
