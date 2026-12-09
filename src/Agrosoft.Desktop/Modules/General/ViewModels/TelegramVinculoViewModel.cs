using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Shared.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.General.ViewModels;

/// <summary>
/// Tarjeta «Telegram» de Mi Perfil (NO está en el prototipo de Figma; agregada con autorización): muestra si la cuenta
/// está vinculada al bot, genera el código que el bot pide (/start + código) y permite desvincular.
/// Un fallo aquí se muestra en la tarjeta y no afecta el resto del perfil.
/// </summary>
public sealed partial class TelegramVinculoViewModel(ITelegramVinculoService servicio, INotificador notificador, INavegadorExterno? navegador = null)
    : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vinculado), nameof(TextoEstado), nameof(TextoBotonCodigo))]
    public partial EstadoTelegram? Estado { get; private set; }

    public bool Vinculado => Estado?.Vinculado == true;

    public string TextoEstado => Estado switch
    {
        null => Error is null ? "Consultando…" : "No se pudo consultar",
        { Vinculado: true, Usuario: { } usuario } => $"Vinculado con @{usuario.TrimStart('@')}",
        { Vinculado: true } => "Vinculado",
        _ => "Sin vincular",
    };

    /// <summary>Código vigente que el usuario debe enviar al bot; null si no se ha pedido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneCodigo), nameof(InstruccionCodigo), nameof(TieneEnlace), nameof(TextoBotonCodigo))]
    public partial CodigoTelegram? Codigo { get; private set; }

    public bool TieneCodigo => Codigo is not null;

    public bool TieneEnlace => Codigo?.Enlace is not null;

    public string InstruccionCodigo => Codigo is { } c
        ? $"En Telegram, escríbele al bot de Agrosoft «/start {c.Codigo}». El código vence en {c.Minutos} minutos."
        : string.Empty;

    public string TextoBotonCodigo => TieneCodigo ? "Generar otro código" : Vinculado ? "Vincular otro Telegram" : "Vincular Telegram";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Libre))]
    public partial bool Ocupado { get; private set; }

    public bool Libre => !Ocupado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEstado))]
    public partial string? Error { get; private set; }

    public async Task CargarAsync(CancellationToken cancellationToken = default) =>
        await EjecutarAsync(async () => Estado = await servicio.ConsultarAsync(cancellationToken));

    [RelayCommand]
    private Task GenerarCodigoAsync() => EjecutarAsync(async () => Codigo = await servicio.GenerarCodigoAsync());

    /// <summary>Vuelve a consultar el estado (después de enviar el código al bot).</summary>
    [RelayCommand]
    private Task ActualizarAsync() => EjecutarAsync(async () =>
    {
        Estado = await servicio.ConsultarAsync();
        if (Vinculado)
        {
            Codigo = null;
        }
    });

    [RelayCommand]
    private Task DesvincularAsync() => EjecutarAsync(async () =>
    {
        await servicio.DesvincularAsync();
        Estado = new EstadoTelegram(false);
        Codigo = null;
        notificador.Mostrar("Telegram desvinculado");
    });

    [RelayCommand]
    private void AbrirBot()
    {
        if (Codigo?.Enlace is { } enlace)
        {
            navegador?.Abrir(enlace);
        }
    }

    private async Task EjecutarAsync(Func<Task> accion)
    {
        if (Ocupado)
        {
            return;
        }

        Ocupado = true;
        Error = null;
        try
        {
            await accion();
        }
        catch (ServicioDatosException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }
}
