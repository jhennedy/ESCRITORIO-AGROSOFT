using Agrosoft.Core.Auth;
using Agrosoft.Desktop.Modules.Auth.ViewModels;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Modules.Shell.ViewModels;

/// <summary>
/// ViewModel de la ventana principal: muestra el Login o el Shell según el estado de la sesión.
/// </summary>
public sealed partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly ISessionService _sessionService;
    private readonly IServiceProvider _serviceProvider;

    public MainViewModel(ISessionService sessionService, IServiceProvider serviceProvider)
    {
        _sessionService = sessionService;
        _serviceProvider = serviceProvider;
        _sessionService.SesionCambiada += AlCambiarSesion;
        ActualizarVista();
    }

    [ObservableProperty]
    public partial ViewModelBase? VistaActual { get; private set; }

    public void Dispose()
    {
        _sessionService.SesionCambiada -= AlCambiarSesion;
        (VistaActual as IDisposable)?.Dispose();
    }

    private void AlCambiarSesion(object? sender, EventArgs e) => ActualizarVista();

    private void ActualizarVista()
    {
        (VistaActual as IDisposable)?.Dispose();

        if (_sessionService.EstaAutenticado)
        {
            var shell = _serviceProvider.GetRequiredService<ShellViewModel>();
            shell.Inicializar();
            VistaActual = shell;
        }
        else
        {
            VistaActual = _serviceProvider.GetRequiredService<LoginViewModel>();
        }
    }
}
