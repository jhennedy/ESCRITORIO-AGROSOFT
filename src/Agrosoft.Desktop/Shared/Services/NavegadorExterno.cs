using System.Diagnostics;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>Abre enlaces en el navegador del sistema (window.open del prototipo).</summary>
public interface INavegadorExterno
{
    void Abrir(string url);
}

public sealed class NavegadorExterno : INavegadorExterno
{
    public void Abrir(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
