using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Desktop.Modules.Common.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Fábrica de páginas. Igual que renderPage() del prototipo: si el rol no puede ver el módulo
/// se muestra la página "Sin acceso".
/// </summary>
public sealed class PageFactory(
    IServiceProvider serviceProvider,
    ISessionService sessionService,
    IPermissionService permissionService) : IPageFactory
{
    public PageViewModel Crear(PageKey pagina, object? parametro = null)
    {
        var definicion = PageCatalog.Obtener(pagina);
        var usuario = sessionService.SesionActual?.Usuario;

        if (usuario is null
            || (definicion.Modulo is { } modulo && !permissionService.PuedeVer(usuario.Rol, modulo)))
        {
            return new NoAccessViewModel(definicion);
        }

        var registro = serviceProvider.GetService<RegistroPaginas>();
        if (registro is not null && registro.TryObtener(pagina, out var tipo))
        {
            var vista = (PageViewModel)serviceProvider.GetRequiredService(tipo);
            vista.Inicializar(pagina, parametro);
            return vista;
        }

        return new ModuloPendienteViewModel(definicion);
    }
}
