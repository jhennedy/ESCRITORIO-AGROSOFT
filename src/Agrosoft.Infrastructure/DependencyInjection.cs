using System.Net.Http.Headers;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Assistant;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Dashboard;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Notifications;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Preferences;
using Agrosoft.Core.Security;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Production;
using Agrosoft.Core.Reports;
using Agrosoft.Core.Sales;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Core.Wiki;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Activities;
using Agrosoft.Infrastructure.Assistant;
using Agrosoft.Infrastructure.Auth;
using Agrosoft.Infrastructure.Configuration;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;
using Agrosoft.Infrastructure.Dashboard;
using Agrosoft.Infrastructure.Notifications;
using Agrosoft.Infrastructure.Phytosanitary;
using Agrosoft.Infrastructure.Preferences;
using Agrosoft.Infrastructure.Sensors;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Production;
using Agrosoft.Infrastructure.Reports;
using Agrosoft.Infrastructure.Sales;
using Agrosoft.Infrastructure.Territory;
using Agrosoft.Infrastructure.Telegram;
using Agrosoft.Infrastructure.Users;
using Agrosoft.Infrastructure.Wiki;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Agrosoft.Infrastructure;

/// <summary>Registro de los servicios de infraestructura en el contenedor de dependencias.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddAgrosoftInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ApiOptions>()
            .Bind(configuration.GetSection(ApiOptions.SectionName))
            .Validate(o => o.EsValida(), "La sección 'Api' de appsettings.json no es válida (BaseUrl http/https absoluta y TimeoutSeconds entre 1 y 300).")
            .ValidateOnStart();

        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName));

        var proveedor = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()?.Proveedor
                        ?? ProveedorAutenticacion.Mock;
        var modoDatos = configuration.GetSection(DatosOptions.SectionName).Get<DatosOptions>()?.Modo
                        ?? ModoDatos.Simulado;
        if (modoDatos == ModoDatos.Api && proveedor != ProveedorAutenticacion.Api)
        {
            // Sin un token real la API rechaza todas las consultas: no tiene sentido mezclar login simulado y datos reales.
            throw new InvalidOperationException(
                "Configuración no válida: \"Datos:Modo\" = \"Api\" requiere \"Auth:Proveedor\" = \"Api\".");
        }

        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<IPreferenciasService, JsonPreferenciasService>();

        // Servicios de datos. Los que tienen implementación real usan la API en modo "Api"; el resto sigue con datos
        // de DEMOSTRACIÓN (marcados como tales en la interfaz) hasta que el backend y el escritorio se conecten.
        var origen = new RegistroOrigenDatos(services, modoDatos);
        origen.Conectado<IDashboardService, DemoDashboardService, ApiDashboardService>();
        origen.Conectado<IReportesService, DemoReportesService, ApiReportesService>();
        origen.Conectado<ISensoresService, DemoSensoresService, ApiSensoresService>();

        // Módulos conectados a NestJS (Etapa 3 en adelante): par (simulado, real).
        origen.Conectado<IUsuariosService, DemoUsuariosService, ApiUsuariosService>();
        origen.Conectado<IPerfilService, DemoPerfilService, ApiPerfilService>();
        origen.Conectado<IRegistroCuentasService, DemoRegistroCuentasService, ApiRegistroCuentasService>();
        origen.Conectado<IRecuperacionContrasenaService, DemoRecuperacionContrasenaService, ApiRecuperacionContrasenaService>();
        origen.Conectado<ITerritorioService, DemoTerritorioService, ApiTerritorioService>();
        origen.Conectado<IInventarioService, DemoInventarioService, ApiInventarioService>();
        origen.Conectado<IReservasInventarioService, DemoReservasInventarioService, ApiReservasInventarioService>();
        origen.Conectado<IMovimientosInventarioService, DemoMovimientosInventarioService, ApiMovimientosInventarioService>();
        origen.Conectado<IActividadesService, DemoActividadesService, ApiActividadesService>();
        origen.Conectado<ITareasService, DemoTareasService, ApiTareasService>();
        origen.Conectado<IFitosanitarioService, DemoFitosanitarioService, ApiFitosanitarioService>();
        origen.Conectado<ICosechasService, DemoCosechasService, ApiCosechasService>();
        origen.Conectado<IVentasService, DemoVentasService, ApiVentasService>();
        origen.Conectado<IWikiService, DemoWikiService, ApiWikiService>();
        origen.Conectado<INotificacionesService, DemoNotificacionesService, ApiNotificacionesService>();
        origen.Conectado<IAsistenteService, DemoAsistenteService, ApiAsistenteService>();
        origen.Conectado<ITelegramVinculoService, DemoTelegramVinculoService, ApiTelegramVinculoService>();
        origen.Conectado<IFinanzasService, ApiFinanzasService>(_ => new DemoFinanzasService(DemoFinanzasService.TransaccionesPrototipo));

        services.AddSingleton<IOrigenDatos>(origen.Construir());

        // Cliente HTTP único y centralizado para la API NestJS.
        services.AddTransient<AuthHeaderHandler>();
        services.AddHttpClient(ApiEndpoints.NombreCliente, (sp, cliente) =>
            {
                var opciones = sp.GetRequiredService<IOptions<ApiOptions>>().Value;
                cliente.BaseAddress = opciones.ObtenerUriBase();
                cliente.Timeout = TimeSpan.FromSeconds(opciones.TimeoutSeconds);
                cliente.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .AddHttpMessageHandler<AuthHeaderHandler>();
        services.AddSingleton<IApiClient, ApiClient>();

        // El proveedor se elige por configuración; las vistas solo conocen IAuthService.
        if (proveedor == ProveedorAutenticacion.Api)
        {
            services.AddSingleton<IAuthService, ApiAuthService>();
        }
        else
        {
            services.AddSingleton<IAuthService, MockAuthService>();
        }

        return services;
    }
}
