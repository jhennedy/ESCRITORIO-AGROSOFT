using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;
using Agrosoft.Core.Wiki;

namespace Agrosoft.Infrastructure.Wiki;

/// <summary>
/// Wiki EPA contra la API NestJS: cada artículo es una ficha de <c>/epas</c>.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/wiki.md. Equivalencias: título = nombre, categoría = tipoEpa, resumen = descripción,
/// contenido = manejo y control (o síntomas si la ficha solo tiene eso), cultivo = primer tipo de cultivo de la wiki
/// («General» si no tiene), autor = quien la creó, fecha = creación.</para>
/// <para>El backend no guarda «Publicado/Borrador» ni las lecturas: el estado se conserva en memoria (pendiente WI1) y
/// las lecturas se muestran en 0 (pendiente WI2).</para>
/// <para>Además se muestran, de solo lectura, las fichas del catálogo público de AgroVisión (SENA), que el backend
/// consulta en https://agrovision.sbs/api/public/v1 (<c>GET /agrovision/catalogo</c>). Su id lleva el prefijo
/// <see cref="PrefijoAgroVision"/>. Si AgroVisión no responde, la Wiki muestra solo los artículos propios.</para>
/// </remarks>
public sealed class ApiWikiService(IApiClient api) : IWikiService
{
    internal const string General = "General";

    internal const string PrefijoAgroVision = "av-";

    internal const string AutorAgroVision = "AgroVisión · SENA";

    /// <summary>WI1: artículos marcados como borrador (id → publicado).</summary>
    private readonly ConcurrentDictionary<string, bool> _publicados = new();

    public IReadOnlyList<string> Categorias { get; } =
        ["Cultivos", "Plagas", "Enfermedades", "Riego", "Fertilización", "Tratamientos", "Siembra", "Cosecha", "Buenas prácticas"];

    public async Task<IReadOnlyList<ArticuloWiki>> ObtenerArticulosAsync(CancellationToken cancellationToken = default)
    {
        var agroVision = CatalogoAgroVisionAsync(cancellationToken);
        var fichas = await api.GetAsync<List<FichaEpaApiDto>>(ApiEndpoints.Epas, cancellationToken);
        var propios = fichas
            .Where(f => !string.IsNullOrEmpty(f.Id))
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => Mapear(f) with { Publicado = !_publicados.TryGetValue(f.Id!, out var p) || p });
        return [.. propios, .. await agroVision];
    }

    /// <summary>Fichas de AgroVisión; vacío si el servicio externo no está disponible (los artículos propios siguen).</summary>
    private async Task<IReadOnlyList<ArticuloWiki>> CatalogoAgroVisionAsync(CancellationToken cancellationToken)
    {
        try
        {
            var catalogo = await api.GetAsync<CatalogoAgroVisionDto>(ApiEndpoints.CatalogoAgroVision, cancellationToken);
            return (catalogo.Fichas ?? [])
                .Where(f => !string.IsNullOrWhiteSpace(f.Id) && !string.IsNullOrWhiteSpace(f.NombreComun))
                .Select(MapearAgroVision)
                .OrderBy(a => a.Categoria, StringComparer.CurrentCulture).ThenBy(a => a.Titulo, StringComparer.CurrentCulture)
                .ToList();
        }
        catch (ServicioDatosException)
        {
            return [];
        }
    }

    public async Task<ArticuloWiki> GuardarArticuloAsync(ArticuloWiki articulo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(articulo);
        if (articulo.SoloLectura || articulo.Id.StartsWith(PrefijoAgroVision, StringComparison.Ordinal))
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("Las fichas de AgroVisión no se pueden modificar desde Agrosoft."));
        }

        var cuerpo = new GuardarFichaEpaRequestDto(articulo.Titulo.Trim(), articulo.Categoria, articulo.Resumen.Trim(), articulo.Contenido);
        var dto = string.IsNullOrEmpty(articulo.Id)
            ? await api.PostAsync<FichaEpaApiDto>(ApiEndpoints.Epas, cuerpo, cancellationToken)
            : await api.PatchAsync<FichaEpaApiDto>(ApiEndpoints.Epa(articulo.Id), cuerpo, cancellationToken);
        var id = dto.Id ?? articulo.Id;
        _publicados[id] = articulo.Publicado;
        return Mapear(dto) with { Id = id, Publicado = articulo.Publicado, Lecturas = articulo.Lecturas };
    }

    public async Task EliminarArticuloAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.StartsWith(PrefijoAgroVision, StringComparison.Ordinal))
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("Las fichas de AgroVisión no se pueden eliminar desde Agrosoft."));
        }

        await api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.Epa(id), cancellationToken: cancellationToken);
        _publicados.TryRemove(id, out _);
    }

    // ── Mapeos (internos para las pruebas) ──

    internal static ArticuloWiki Mapear(FichaEpaApiDto dto) => new(
        dto.Id ?? string.Empty,
        dto.Nombre ?? string.Empty,
        Categoria(dto.TipoEpa),
        dto.TiposCultivo?.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Nombre))?.Nombre ?? General,
        dto.Descripcion ?? string.Empty,
        dto.ManejoYControl is { Length: > 0 } manejo ? manejo : dto.Sintomas ?? string.Empty,
        dto.CreadoPor ?? string.Empty,
        DateOnly.FromDateTime((dto.CreatedAt ?? DateTimeOffset.Now).ToLocalTime().DateTime),
        true,
        0);

    /// <summary>Los tipos del catálogo web («plaga», «enfermedad») se muestran con la categoría de Figma.</summary>
    internal static string Categoria(string? tipoEpa) => tipoEpa?.Trim().ToLowerInvariant() switch
    {
        "plaga" or "plagas" => "Plagas",
        "enfermedad" or "enfermedades" => "Enfermedades",
        null or "" => "Cultivos",
        _ => tipoEpa.Trim(),
    };

    // ── AgroVisión ──

    /// <summary>Tipo de ficha de AgroVisión → categoría de Figma.</summary>
    internal static string CategoriaAgroVision(string? tipo) => tipo?.Trim().ToLowerInvariant() switch
    {
        "enfermedad" => "Enfermedades",
        "plaga" => "Plagas",
        "deficiencia" => "Fertilización",
        _ => "Cultivos",
    };

    internal static ArticuloWiki MapearAgroVision(FichaAgroVisionDto f) => new(
        PrefijoAgroVision + f.Id,
        f.NombreComun!.Trim(),
        CategoriaAgroVision(f.Tipo),
        f.Cultivo?.Trim().ToLowerInvariant() switch
        {
            null or "" => General,
            "cafe" or "café" => "Café",
            var otro => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(otro),
        },
        Texto(f.Descripcion),
        ContenidoAgroVision(f),
        AutorAgroVision,
        DateOnly.MinValue,
        true,
        0,
        SoloLectura: true,
        FotoUrl: Uri.TryCreate(f.FotoUrl, UriKind.Absolute, out var foto) && foto.Scheme == Uri.UriSchemeHttps ? foto.AbsoluteUri : null);

    /// <summary>Contenido con el formato de la Wiki (## encabezados, - listas).</summary>
    internal static string ContenidoAgroVision(FichaAgroVisionDto f)
    {
        var texto = new StringBuilder();
        void Seccion(string titulo, string? cuerpo)
        {
            if (!string.IsNullOrWhiteSpace(cuerpo))
            {
                texto.Append("## ").AppendLine(titulo).AppendLine(Texto(cuerpo)).AppendLine();
            }
        }

        void Lista(string titulo, IReadOnlyList<string>? elementos)
        {
            var validos = (elementos ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
            if (validos.Count > 0)
            {
                texto.Append("## ").AppendLine(titulo);
                foreach (var e in validos)
                {
                    texto.Append("- ").AppendLine(char.ToUpper(e.Trim()[0], CultureInfo.CurrentCulture) + e.Trim()[1..]);
                }

                texto.AppendLine();
            }
        }

        Seccion("Síntomas", f.Sintomas);
        Lista("Partes de la planta afectadas", f.OrganosAfectados);
        Lista("Hospederos", f.Hospederos);
        Seccion("Medidas de contención", TextoDe(f.MedidasContencion));
        Seccion("Protocolo químico", TextoDe(f.ProtocoloQuimico));
        Seccion("Nombre científico", f.NombreCientifico);
        Lista("Otros nombres", f.Sinonimos);
        texto.Append("Fuente: AgroVisión · SENA (agrovision.sbs). ")
            .Append(f.Avalada == true ? "Ficha avalada por agrónomos." : "Ficha aún no avalada por un agrónomo.");
        return texto.ToString().Trim();
    }

    /// <summary>Saltos de línea de Windows a \n y sin espacios sobrantes.</summary>
    private static string Texto(string? valor) => (valor ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    /// <summary>Medidas y protocolo aún no tienen formato publicado: se muestran si son texto o lista de textos.</summary>
    private static string? TextoDe(JsonElement? valor) => valor switch
    {
        { ValueKind: JsonValueKind.String } v => v.GetString(),
        { ValueKind: JsonValueKind.Array } v => string.Join("\n", v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => "- " + e.GetString())),
        _ => null,
    };
}
