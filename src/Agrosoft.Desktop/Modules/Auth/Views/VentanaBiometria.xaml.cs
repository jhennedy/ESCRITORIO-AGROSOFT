using System.IO;
using System.Text.Json;
using System.Windows;
using Agrosoft.Desktop.Modules.Auth.Services;
using Microsoft.Web.WebView2.Core;

namespace Agrosoft.Desktop.Modules.Auth.Views;

/// <summary>
/// Abre wwwroot/biometria/reconocimiento.html en WebView2 y espera el resultado del modelo de Teachable Machine.
/// Si reconoce a alguien: DialogResult = true y <see cref="UsuarioReconocido"/> trae la clase reconocida.
/// </summary>
public partial class VentanaBiometria : Window
{
    private const string Host = "agrosoft-biometria.local";
    private readonly ModoBiometrico _modo;

    public VentanaBiometria(ModoBiometrico modo)
    {
        _modo = modo;
        InitializeComponent();
        Title = $"AGROSOFT · Ingreso por {Nombre(modo).ToLowerInvariant()}";
        Titulo.Text = $"Ingreso por {Nombre(modo).ToLowerInvariant()}";
        Loaded += async (_, _) => await InicializarAsync();
        Closed += (_, _) => Navegador.Dispose(); // apaga la cámara y el micrófono al cerrar
    }

    public string? UsuarioReconocido { get; private set; }

    private static string Nombre(ModoBiometrico modo) => modo switch
    {
        ModoBiometrico.Rostro => "Rostro",
        ModoBiometrico.Voz => "Voz",
        _ => "Postura",
    };

    private async Task InicializarAsync()
    {
        try
        {
            // Los datos de WebView2 van al perfil del usuario: la carpeta del programa puede no admitir escritura.
            var datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Agrosoft", "WebView2");
            var entorno = await CoreWebView2Environment.CreateAsync(userDataFolder: datos);
            await Navegador.EnsureCoreWebView2Async(entorno);
        }
        catch (Exception ex)
        {
            MostrarError($"No se pudo iniciar el componente de cámara (WebView2 Runtime). {ex.Message}");
            return;
        }

        var core = Navegador.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;

        // Sirve wwwroot/biometria como https://agrosoft-biometria.local (la cámara exige un origen seguro).
        var carpeta = Path.Combine(AppContext.BaseDirectory, "wwwroot", "biometria");
        core.SetVirtualHostNameToFolderMapping(Host, carpeta, CoreWebView2HostResourceAccessKind.Allow);

        // Solo la página propia puede usar la cámara y el micrófono, sin preguntar.
        core.PermissionRequested += (_, e) =>
        {
            if (e.PermissionKind is CoreWebView2PermissionKind.Camera or CoreWebView2PermissionKind.Microphone
                && e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase))
            {
                e.State = CoreWebView2PermissionState.Allow;
            }
        };

        core.WebMessageReceived += AlRecibirMensaje;
        core.NavigationCompleted += async (_, e) =>
        {
            if (e.IsSuccess)
            {
                await IniciarAsync();
            }
            else
            {
                MostrarError("No se pudo cargar la página de reconocimiento.");
            }
        };

        core.Navigate($"https://{Host}/reconocimiento.html");
    }

    private async Task IniciarAsync()
    {
        BotonReintentar.IsEnabled = false;
        Estado.Text = _modo == ModoBiometrico.Voz ? "Di tu palabra de acceso..." : "Mira a la cámara...";
        var modo = _modo.ToString().ToLowerInvariant();
        await Navegador.CoreWebView2.ExecuteScriptAsync($"iniciar('{modo}')");
    }

    /// <summary>La página envía {"tipo":"ok","usuario":"..."} o {"tipo":"error","mensaje":"..."}.</summary>
    private void AlRecibirMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var json = JsonDocument.Parse(e.TryGetWebMessageAsString() ?? "{}");
            var raiz = json.RootElement;
            var tipo = raiz.TryGetProperty("tipo", out var t) ? t.GetString() : null;

            if (tipo == "ok" && raiz.TryGetProperty("usuario", out var u) && !string.IsNullOrWhiteSpace(u.GetString()))
            {
                UsuarioReconocido = u.GetString()!.Trim();
                DialogResult = true;
            }
            else
            {
                MostrarError(raiz.TryGetProperty("mensaje", out var m) ? m.GetString() : null);
            }
        }
        catch (JsonException)
        {
            // Mensaje que no viene de nuestra página: se ignora.
        }
    }

    private void MostrarError(string? mensaje)
    {
        Estado.Text = string.IsNullOrWhiteSpace(mensaje) ? "No se pudo reconocer. Inténtalo de nuevo." : mensaje;
        BotonReintentar.IsEnabled = Navegador.CoreWebView2 is not null;
    }

    private async void AlReintentar(object sender, RoutedEventArgs e) => await IniciarAsync();
}
