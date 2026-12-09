using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;

namespace Agrosoft.Infrastructure.Telegram;

/// <summary>Vínculo con el bot de Telegram contra la API NestJS (módulo telegram/vinculos del backend).</summary>
public sealed class ApiTelegramVinculoService(IApiClient api) : ITelegramVinculoService
{
    internal const string RutaCodigo = "telegram/codigo";
    internal const string RutaMiVinculo = "telegram/mi-vinculo";

    public async Task<EstadoTelegram> ConsultarAsync(CancellationToken cancellationToken = default)
    {
        var dto = await api.GetAsync<EstadoDto>(RutaMiVinculo, cancellationToken);
        return new EstadoTelegram(dto.Vinculado, string.IsNullOrWhiteSpace(dto.Username) ? null : dto.Username.Trim(), dto.VinculadoEn);
    }

    public async Task<CodigoTelegram> GenerarCodigoAsync(CancellationToken cancellationToken = default)
    {
        var dto = await api.PostAsync<CodigoDto>(RutaCodigo, null, cancellationToken);
        if (string.IsNullOrWhiteSpace(dto.Codigo))
        {
            throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
        }

        return new CodigoTelegram(dto.Codigo.Trim(), dto.Minutos > 0 ? dto.Minutos : 10, string.IsNullOrWhiteSpace(dto.Enlace) ? null : dto.Enlace);
    }

    public Task DesvincularAsync(CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Delete, RutaMiVinculo, null, cancellationToken);

    private sealed record EstadoDto(bool Vinculado, string? Username, DateTimeOffset? VinculadoEn);

    private sealed record CodigoDto(string? Codigo, int Minutos, string? Enlace);
}
