using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Relación página → ViewModel. Cada módulo registra sus páginas en
/// Configuration/DesktopServiceCollectionExtensions con <see cref="RegistroPaginasExtensions.AddPagina{T}"/>.
/// </summary>
public sealed class RegistroPaginas
{
    private readonly Dictionary<PageKey, Type> _paginas = [];

    public void Registrar(PageKey pagina, Type tipoViewModel) => _paginas[pagina] = tipoViewModel;

    public bool TryObtener(PageKey pagina, out Type tipoViewModel) => _paginas.TryGetValue(pagina, out tipoViewModel!);

    public bool EstaImplementada(PageKey pagina) => _paginas.ContainsKey(pagina);
}

public static class RegistroPaginasExtensions
{
    /// <summary>Registra el ViewModel (transitorio) que muestra una página.</summary>
    public static IServiceCollection AddPagina<TViewModel>(this IServiceCollection services, params PageKey[] paginas)
        where TViewModel : PageViewModel
    {
        ArgumentNullException.ThrowIfNull(paginas);
        services.AddTransient<TViewModel>();
        var registro = services
            .Where(d => d.ServiceType == typeof(RegistroPaginas))
            .Select(d => d.ImplementationInstance)
            .OfType<RegistroPaginas>()
            .FirstOrDefault();
        if (registro is null)
        {
            registro = new RegistroPaginas();
            services.AddSingleton(registro);
        }

        foreach (var pagina in paginas)
        {
            registro.Registrar(pagina, typeof(TViewModel));
        }

        return services;
    }
}
