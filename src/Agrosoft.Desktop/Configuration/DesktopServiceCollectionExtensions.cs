using Agrosoft.Desktop.Modules.Activities.ViewModels;
using Agrosoft.Desktop.Modules.Auth.ViewModels;
using Agrosoft.Desktop.Modules.Dashboard.ViewModels;
using Agrosoft.Desktop.Modules.Finance.ViewModels;
using Agrosoft.Desktop.Modules.General.ViewModels;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Modules.Shell.Views;
using Agrosoft.Desktop.Modules.Inventory.ViewModels;
using Agrosoft.Desktop.Modules.Phytosanitary.ViewModels;
using Agrosoft.Desktop.Modules.Production.ViewModels;
using Agrosoft.Desktop.Modules.Reports.ViewModels;
using Agrosoft.Desktop.Modules.Sales.ViewModels;
using Agrosoft.Desktop.Modules.Sensors.ViewModels;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Modules.Users.ViewModels;
using Agrosoft.Desktop.Modules.Wiki.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Desktop.Configuration;

/// <summary>Registro de servicios, ViewModels y ventanas de la capa de presentación.</summary>
public static class DesktopServiceCollectionExtensions
{
    public static IServiceCollection AddAgrosoftDesktop(this IServiceCollection services)
    {
        // Servicios de presentación
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<IPageFactory, PageFactory>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INotificador, Notificador>();
        services.AddSingleton<IContextoCultivo, ContextoCultivoService>();
        services.AddSingleton<INavegadorExterno, NavegadorExterno>();
        services.AddSingleton<ISelectorArchivos, SelectorArchivos>();
        services.AddSingleton<Modules.Auth.Services.IPlantillasBiometricas>(_ => new Modules.Auth.Services.PlantillasBiometricasDpapi());
        services.AddSingleton<Modules.Auth.Services.ReconocedorBiometrico>();
        services.AddSingleton<Modules.Auth.Services.IReconocedorBiometrico>(sp => sp.GetRequiredService<Modules.Auth.Services.ReconocedorBiometrico>());
        services.AddSingleton<Modules.Auth.Services.IEnrolamientoBiometrico>(sp => sp.GetRequiredService<Modules.Auth.Services.ReconocedorBiometrico>());
        services.AddSingleton<Modules.Auth.Services.IAccesosBiometricos>(_ => new Modules.Auth.Services.AccesosBiometricosDpapi());

        // ViewModels
        services.AddSingleton<MainViewModel>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<ShellViewModel>();
        services.AddTransient<SidebarViewModel>();
        services.AddTransient<HeaderViewModel>();
        services.AddTransient<AsistenteViewModel>();
        services.AddTransient<BarraCultivoViewModel>();

        // Páginas de cada módulo (PageKey → ViewModel)
        services.AddPagina<DashboardViewModel>(PageKey.Dashboard);
        services.AddPagina<UnidadesViewModel>(PageKey.Unidades);
        services.AddPagina<DetalleUnidadViewModel>(PageKey.DetalleUnidad);
        services.AddPagina<CalendarioViewModel>(PageKey.Calendario);
        services.AddPagina<ActividadesViewModel>(PageKey.Actividades);
        services.AddPagina<SensoresViewModel>(PageKey.Sensores);
        services.AddPagina<InventarioViewModel>(PageKey.Inventario);
        services.AddPagina<ItemFormularioViewModel>(PageKey.RegistrarInsumo);
        services.AddPagina<DetalleInsumoViewModel>(PageKey.DetalleInsumo);
        services.AddPagina<DetalleHerramientaViewModel>(PageKey.DetalleHerramienta);
        services.AddPagina<WikiViewModel>(PageKey.Wiki);
        services.AddPagina<NotificacionesViewModel>(PageKey.Notificaciones);
        services.AddPagina<PerfilViewModel>(PageKey.Perfil);
        services.AddPagina<ConfiguracionViewModel>(PageKey.Configuracion);
        services.AddPagina<FinanzasViewModel>(PageKey.Finanzas);
        services.AddPagina<RegistrarTransaccionViewModel>(PageKey.RegistrarTransaccion);
        services.AddPagina<MetasViewModel>(PageKey.Metas);
        services.AddPagina<UsuariosViewModel>(PageKey.Usuarios);
        services.AddPagina<ReportesViewModel>(PageKey.Reportes);
        services.AddPagina<ContingenciasViewModel>(PageKey.Incidencias);
        services.AddPagina<TratamientosViewModel>(PageKey.Tratamientos);
        services.AddPagina<CosechasViewModel>(PageKey.Cosechas);
        services.AddPagina<VentasViewModel>(PageKey.Ventas);
        services.AddPagina<NuevaVentaViewModel>(PageKey.NuevaVenta);
        services.AddPagina<DetalleVentaViewModel>(PageKey.DetalleVenta);
        services.AddPagina<FacturaViewModel>(PageKey.Factura);

        // Ventanas
        services.AddSingleton<MainWindow>();

        return services;
    }
}
