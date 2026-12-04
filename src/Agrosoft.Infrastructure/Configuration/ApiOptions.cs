namespace Agrosoft.Infrastructure.Configuration;

/// <summary>
/// Configuración centralizada de la API NestJS (sección "Api" de appsettings.json).
/// Ninguna vista ni ViewModel debe contener direcciones URL: todas salen de aquí.
/// </summary>
public sealed class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>URL base de la API, por ejemplo http://localhost:3000/.</summary>
    public string BaseUrl { get; set; } = "http://localhost:3000/";

    /// <summary>Tiempo máximo de espera por solicitud, en segundos.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Devuelve la URL base como <see cref="Uri"/> terminada en "/" para que las rutas relativas se combinen bien.</summary>
    public Uri ObtenerUriBase()
    {
        var url = BaseUrl.Trim();
        return new Uri(url.EndsWith('/') ? url : url + "/", UriKind.Absolute);
    }

    public bool EsValida() =>
        Uri.TryCreate(BaseUrl?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && TimeoutSeconds is > 0 and <= 300;
}
