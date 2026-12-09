using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Telegram;

/// <summary>Vínculo SIMULADO (modo demostración): da siempre el mismo código y nunca queda vinculado de verdad.</summary>
public sealed class DemoTelegramVinculoService : ITelegramVinculoService
{
    public const string CodigoSimulado = "123456";

    public Task<EstadoTelegram> ConsultarAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new EstadoTelegram(false));

    public Task<CodigoTelegram> GenerarCodigoAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new CodigoTelegram(CodigoSimulado, 10));

    public Task DesvincularAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
