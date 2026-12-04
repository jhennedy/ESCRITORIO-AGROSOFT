using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Modules.Shell.Messages;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>
/// Estructura principal tras iniciar sesión (Layout.tsx): menú lateral, barra superior,
/// contenido de la página actual y diálogo de confirmación de cierre de sesión.
/// </summary>
public sealed partial class ShellViewModel : ViewModelBase, IRecipient<CierreSesionSolicitadoMessage>, IDisposable
{
    private readonly IAuthService _authService;
    private readonly IMessenger _messenger;
    private readonly IContextoCultivo _contextoCultivo;
    private readonly IOrigenDatos _origenDatos;

    public ShellViewModel(
        INavigationService navigationService,
        SidebarViewModel sidebar,
        HeaderViewModel header,
        AsistenteViewModel asistente,
        BarraCultivoViewModel barraCultivo,
        IDialogService dialogos,
        INotificador notificador,
        IContextoCultivo contextoCultivo,
        IAuthService authService,
        IMessenger messenger,
        IOrigenDatos origenDatos)
    {
        _contextoCultivo = contextoCultivo;
        _origenDatos = origenDatos;
        Dialogos = dialogos;
        Notificador = notificador;
        Navegacion = navigationService;
        Sidebar = sidebar;
        Header = header;
        Asistente = asistente;
        BarraCultivo = barraCultivo;
        _authService = authService;
        _messenger = messenger;
        _messenger.Register(this);
        Navegacion.Navegado += AlNavegar;
    }

    public INavigationService Navegacion { get; }

    public SidebarViewModel Sidebar { get; }

    public HeaderViewModel Header { get; }

    public AsistenteViewModel Asistente { get; }

    /// <summary>Barra del cultivo activo sobre el contenido de las páginas de campo.</summary>
    public BarraCultivoViewModel BarraCultivo { get; }

    /// <summary>Ventana modal abierta por la página actual (se muestra sobre toda la ventana).</summary>
    public IDialogService Dialogos { get; }

    /// <summary>Aviso emergente de confirmación (arriba a la derecha).</summary>
    public INotificador Notificador { get; }

    [ObservableProperty]
    public partial bool MostrarDialogoCierreSesion { get; set; }

    /// <summary>
    /// true si la aplicación trabaja con la API pero la página actual todavía usa datos de demostración:
    /// se muestra la etiqueta «Datos de demostración» para no hacerlos pasar por datos de PostgreSQL.
    /// </summary>
    [ObservableProperty]
    public partial bool DatosDemostracion { get; private set; }

    /// <summary>
    /// Una página muestra datos de demostración si alguno de los servicios que recibe en su constructor lo es.
    /// Así la etiqueta desaparece sola en cuanto un módulo se conecta a la API, sin listas que mantener a mano.
    /// Se excluyen los parámetros marcados con <see cref="Shared.SoloEnModoSimuladoAttribute"/>.
    /// </summary>
    internal static bool UsaDatosSimulados(Type? pagina, IOrigenDatos origen) =>
        pagina is not null && origen.ModoApi
        && pagina.GetConstructors().SelectMany(c => c.GetParameters())
            .Where(p => !p.IsDefined(typeof(Shared.SoloEnModoSimuladoAttribute), inherit: false))
            .Any(p => origen.EsSimulado(p.ParameterType));

    private void AlNavegar(object? sender, EventArgs e) =>
        DatosDemostracion = UsaDatosSimulados(Navegacion.VistaActual?.GetType(), _origenDatos);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmarCierreSesionCommand))]
    public partial bool CerrandoSesion { get; set; }

    /// <summary>Abre el Dashboard como página inicial.</summary>
    public void Inicializar()
    {
        // Cada sesión empieza en modo general (clearCultivo al iniciar sesión en App.tsx).
        _contextoCultivo.Limpiar();
        Navegacion.Reiniciar();
        Navegacion.NavegarA(PageKey.Dashboard);
        _ = Header.CargarNotificacionesAsync();
    }

    public void Receive(CierreSesionSolicitadoMessage message) => MostrarDialogoCierreSesion = true;

    [RelayCommand]
    private void CancelarCierreSesion() => MostrarDialogoCierreSesion = false;

    private bool PuedeConfirmarCierreSesion() => !CerrandoSesion;

    [RelayCommand(CanExecute = nameof(PuedeConfirmarCierreSesion))]
    private async Task ConfirmarCierreSesionAsync()
    {
        CerrandoSesion = true;
        try
        {
            MostrarDialogoCierreSesion = false;
            Navegacion.Reiniciar();
            _contextoCultivo.Limpiar();
            await _authService.CerrarSesionAsync();
        }
        finally
        {
            CerrandoSesion = false;
        }
    }

    public void Dispose()
    {
        _messenger.UnregisterAll(this);
        Navegacion.Navegado -= AlNavegar;
        Sidebar.Dispose();
        Header.Dispose();
        BarraCultivo.Dispose();
    }
}
