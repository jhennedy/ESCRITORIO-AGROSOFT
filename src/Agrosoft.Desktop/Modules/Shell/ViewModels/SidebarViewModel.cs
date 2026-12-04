using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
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
/// Menú lateral. Muestra solo los módulos que el rol puede ver (visibleGroups de Layout.tsx) y cambia de grupos
/// según haya o no un cultivo activo (activeGroups: GENERAL_GROUPS o CROP_GROUPS; los accesos directos
/// Wiki EPA y Reportes solo aparecen en modo general).
/// </summary>
public sealed partial class SidebarViewModel : ViewModelBase, IDisposable
{
    private readonly INavigationService _navigationService;
    private readonly IMessenger _messenger;
    private readonly IContextoCultivo _contextoCultivo;
    private readonly IPermissionService _permissionService;
    private readonly Rol? _rol;

    public SidebarViewModel(
        INavigationService navigationService,
        ISessionService sessionService,
        IPermissionService permissionService,
        IContextoCultivo contextoCultivo,
        IMessenger messenger)
    {
        ArgumentNullException.ThrowIfNull(sessionService);
        ArgumentNullException.ThrowIfNull(permissionService);
        _navigationService = navigationService;
        _messenger = messenger;
        _contextoCultivo = contextoCultivo;
        _permissionService = permissionService;
        _rol = sessionService.SesionActual?.Usuario.Rol;

        Dashboard = new NavItemViewModel(new NavEntryDefinition(
            "dashboard", "Dashboard", "LayoutDashboard", PageKey.Dashboard, null, ModoNavegacion.General | ModoNavegacion.Cultivo));
        Inferiores = NavigationCatalog.Inferiores.Where(d => EsVisible(d, ModoNavegacion.General)).Select(d => new NavItemViewModel(d)).ToList();
        Grupos = [];
        Directos = [];
        ConstruirGrupos();

        _navigationService.Navegado += AlNavegar;
        _contextoCultivo.Cambiado += AlCambiarCultivo;
    }

    public NavItemViewModel Dashboard { get; }

    [ObservableProperty]
    public partial IReadOnlyList<NavItemViewModel> Grupos { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<NavItemViewModel> Directos { get; private set; }

    public IReadOnlyList<NavItemViewModel> Inferiores { get; }

    /// <summary>True cuando el menú muestra los grupos del cultivo activo.</summary>
    public bool EnModoCultivo => _contextoCultivo.HayCultivoActivo;

    private IEnumerable<NavItemViewModel> TodosLosElementos =>
        new[] { Dashboard }.Concat(Grupos).Concat(Directos).Concat(Inferiores);

    [RelayCommand]
    private void Navegar(NavItemViewModel? elemento)
    {
        if (elemento is null)
        {
            return;
        }

        // Igual que el prototipo: "Territorio y cultivo" con un cultivo activo vuelve al modo general.
        if (elemento.Pagina == PageKey.Unidades && _contextoCultivo.HayCultivoActivo)
        {
            _contextoCultivo.Limpiar();
        }

        _navigationService.NavegarA(elemento.Pagina);
    }

    [RelayCommand]
    private void SolicitarCierreSesion() => _messenger.Send(new CierreSesionSolicitadoMessage());

    public void Dispose()
    {
        _navigationService.Navegado -= AlNavegar;
        _contextoCultivo.Cambiado -= AlCambiarCultivo;
    }

    private bool EsVisible(NavEntryDefinition d, ModoNavegacion modo) =>
        d.Modos.HasFlag(modo)
        && (d.Modulo is null || (_rol is { } r && _permissionService.PuedeVer(r, d.Modulo.Value)));

    private void ConstruirGrupos()
    {
        var modo = _contextoCultivo.HayCultivoActivo ? ModoNavegacion.Cultivo : ModoNavegacion.General;
        Grupos = NavigationCatalog.Grupos.Where(d => EsVisible(d, modo)).Select(d => new NavItemViewModel(d)).ToList();
        Directos = modo == ModoNavegacion.General
            ? NavigationCatalog.Directos.Where(d => EsVisible(d, modo)).Select(d => new NavItemViewModel(d)).ToList()
            : [];
        OnPropertyChanged(nameof(EnModoCultivo));
        ActualizarActivos();
    }

    private void AlCambiarCultivo(object? sender, EventArgs e) => ConstruirGrupos();

    private void AlNavegar(object? sender, EventArgs e) => ActualizarActivos();

    private void ActualizarActivos()
    {
        // Las subpáginas (detalle, formularios) resaltan la opción de su módulo, como groupActive en Layout.tsx.
        var actual = _navigationService.PaginaActual is { } pagina ? PageCatalog.Obtener(pagina).OpcionDelMenu : (PageKey?)null;
        foreach (var elemento in TodosLosElementos)
        {
            elemento.EstaActivo = elemento.Pagina == actual;
        }
    }
}
