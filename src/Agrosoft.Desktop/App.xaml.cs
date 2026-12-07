using System.Windows.Threading;
using System.Windows;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Configuration;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Modules.Shell.Views;
using Agrosoft.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Desktop;

/// <summary>
/// Punto de entrada. Construye el host genérico (configuración, registro y DI) y muestra la ventana principal.
/// </summary>
public partial class App : Application
{
    private IHost? _host;
    private ILogger<App>? _logger;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Las fechas se escriben y muestran como en los campos de fecha del prototipo: 01/10/2026.
        var cultura = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.CurrentCulture.Clone();
        cultura.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        System.Globalization.CultureInfo.CurrentCulture = cultura;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = cultura;
        RegistrarManejadoresDeErrores();

        try
        {
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                Args = e.Args,
                ContentRootPath = AppContext.BaseDirectory,
            });

            // Configuración propia de cada computador (p. ej. la URL del túnel). No se sube a Git.
            builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false);

            builder.Logging.ClearProviders();
            builder.Logging.AddDebug();

            builder.Services
                .AddAgrosoftInfrastructure(builder.Configuration)
                .AddAgrosoftDesktop();

            _host = builder.Build();
            _host.Start();
            _logger = _host.Services.GetRequiredService<ILogger<App>>();

            var ventana = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = ventana;
            Shared.Controls.InterlineadoPrototipo.Activar(ventana);
            ventana.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"No se pudo iniciar Agrosoft.\n\n{ex.Message}\n\nRevisa el archivo appsettings.json.",
                "Agrosoft - Error de inicio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            _host.Services.GetService<MainViewModel>()?.Dispose();
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            _host.Dispose();
        }

        base.OnExit(e);
    }

    private void RegistrarManejadoresDeErrores()
    {
        DispatcherUnhandledException += AlOcurrirErrorEnInterfaz;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            RegistrarError(args.ExceptionObject as Exception, "Error no controlado en el dominio de la aplicación.");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            RegistrarError(args.Exception, "Excepción no observada en una tarea.");
            args.SetObserved();
        };
    }

    private void AlOcurrirErrorEnInterfaz(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        RegistrarError(e.Exception, "Error no controlado en la interfaz.");

        // Fallo esperado al guardar o consultar datos (API caída, sin permiso, validación…): su mensaje ya es comprensible.
        var errorDatos = e.Exception as ServicioDatosException ?? e.Exception.InnerException as ServicioDatosException;
        MessageBox.Show(
            errorDatos is not null
                ? $"{errorDatos.Message}\n\nLa acción no se completó."
                : "Ocurrió un error inesperado. La acción no se completó, pero puedes seguir usando la aplicación.",
            "Agrosoft",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

#pragma warning disable CA1848 // Errores excepcionales: no se requiere LoggerMessage de alto rendimiento.
    private void RegistrarError(Exception? ex, string mensaje) => _logger?.LogError(ex, "{Mensaje}", mensaje);
#pragma warning restore CA1848
}
