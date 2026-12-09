using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.General.ViewModels;
using Agrosoft.Desktop.Shared.Services;

namespace Agrosoft.Desktop.Tests.Modules.General;

/// <summary>Tarjeta «Telegram» de Mi Perfil (fuera del prototipo, autorizada).</summary>
public class TelegramVinculoTests
{
    private sealed class TelegramFalso : ITelegramVinculoService
    {
        public EstadoTelegram Estado { get; set; } = new(false);
        public string? Error { get; set; }
        public List<string> Llamadas { get; } = [];

        public Task<EstadoTelegram> ConsultarAsync(CancellationToken cancellationToken = default)
        {
            Llamadas.Add("consultar");
            return Error is null ? Task.FromResult(Estado) : throw new ServicioDatosException(Error);
        }

        public Task<CodigoTelegram> GenerarCodigoAsync(CancellationToken cancellationToken = default)
        {
            Llamadas.Add("codigo");
            return Error is null ? Task.FromResult(new CodigoTelegram("482913", 10, "https://t.me/AgrosoftBot?start=482913")) : throw new ServicioDatosException(Error);
        }

        public Task DesvincularAsync(CancellationToken cancellationToken = default)
        {
            Llamadas.Add("desvincular");
            Estado = new EstadoTelegram(false);
            return Task.CompletedTask;
        }
    }

    private sealed class NavegadorFalso : INavegadorExterno
    {
        public string? Abierto { get; private set; }

        public void Abrir(string url) => Abierto = url;
    }

    [Fact]
    public async Task Cargar_SinVincular_MuestraEstadoYBotonVincular()
    {
        var vm = new TelegramVinculoViewModel(new TelegramFalso(), new Notificador());

        await vm.CargarAsync();

        Assert.False(vm.Vinculado);
        Assert.Equal(("Sin vincular", "Vincular Telegram"), (vm.TextoEstado, vm.TextoBotonCodigo));
    }

    [Fact]
    public async Task Cargar_Vinculado_MuestraElUsuarioDeTelegram()
    {
        var vm = new TelegramVinculoViewModel(new TelegramFalso { Estado = new EstadoTelegram(true, "jhenn") }, new Notificador());

        await vm.CargarAsync();

        Assert.True(vm.Vinculado);
        Assert.Equal("Vinculado con @jhenn", vm.TextoEstado);
    }

    [Fact]
    public async Task GenerarCodigo_MuestraCodigoInstruccionYAbreElBot()
    {
        var navegador = new NavegadorFalso();
        var vm = new TelegramVinculoViewModel(new TelegramFalso(), new Notificador(), navegador);

        await vm.GenerarCodigoCommand.ExecuteAsync(null);
        vm.AbrirBotCommand.Execute(null);

        Assert.Equal("482913", vm.Codigo?.Codigo);
        Assert.Contains("/start 482913", vm.InstruccionCodigo);
        Assert.Equal("Generar otro código", vm.TextoBotonCodigo);
        Assert.Equal("https://t.me/AgrosoftBot?start=482913", navegador.Abierto);
    }

    [Fact]
    public async Task Actualizar_TrasVincularEnElBot_QuitaElCodigo()
    {
        var servicio = new TelegramFalso();
        var vm = new TelegramVinculoViewModel(servicio, new Notificador());
        await vm.GenerarCodigoCommand.ExecuteAsync(null);

        servicio.Estado = new EstadoTelegram(true, "jhenn");
        await vm.ActualizarCommand.ExecuteAsync(null);

        Assert.True(vm.Vinculado);
        Assert.False(vm.TieneCodigo);
    }

    [Fact]
    public async Task Desvincular_AvisaYQuedaSinVincular()
    {
        var servicio = new TelegramFalso { Estado = new EstadoTelegram(true, "jhenn") };
        var notificador = new Notificador();
        var vm = new TelegramVinculoViewModel(servicio, notificador);
        await vm.CargarAsync();

        await vm.DesvincularCommand.ExecuteAsync(null);

        Assert.False(vm.Vinculado);
        Assert.Equal("Telegram desvinculado", notificador.Mensaje);
        Assert.Contains("desvincular", servicio.Llamadas);
    }

    [Fact]
    public async Task ErrorDelServidor_SeMuestraEnLaTarjeta()
    {
        var vm = new TelegramVinculoViewModel(new TelegramFalso { Error = "Sin conexión" }, new Notificador());

        await vm.CargarAsync();

        Assert.Equal(("Sin conexión", "No se pudo consultar"), (vm.Error, vm.TextoEstado));
        Assert.False(vm.Ocupado);
    }

    [Fact]
    public async Task Perfil_ConServicioTelegram_ConsultaElVinculoAlCargar()
    {
        var servicio = new TelegramFalso { Estado = new EstadoTelegram(true) };
        var perfil = new PerfilViewModel(Sesiones.Con(Rol.Aprendiz), new Notificador(), new DialogService(), new SelectorVacio(), telegram: servicio);

        await perfil.EjecutarCargaAsync();

        Assert.NotNull(perfil.Telegram);
        Assert.True(perfil.Telegram.Vinculado);
        Assert.Null(perfil.ErrorCarga);
    }

    private sealed class SelectorVacio : ISelectorArchivos
    {
        public string? SeleccionarImagen() => null;

        public string? GuardarComo(string nombreSugerido, string filtro) => null;
    }
}
