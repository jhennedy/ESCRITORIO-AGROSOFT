namespace Agrosoft.Core.Wiki;

/// <summary>Artículo de la Wiki EPA (Articulo de WikiAgronomica.tsx).</summary>
public sealed record ArticuloWiki(
    string Id,
    string Titulo,
    string Categoria,
    string Cultivo,
    string Resumen,
    string Contenido,
    string Autor,
    DateOnly Fecha,
    bool Publicado,
    int Lecturas,
    bool SoloLectura = false,
    string? FotoUrl = null);

/// <summary>Base de conocimiento agronómico.</summary>
public interface IWikiService
{
    /// <summary>Categorías de artículo, en el orden del prototipo (CAT_META).</summary>
    IReadOnlyList<string> Categorias { get; }

    Task<IReadOnlyList<ArticuloWiki>> ObtenerArticulosAsync(CancellationToken cancellationToken = default);

    Task<ArticuloWiki> GuardarArticuloAsync(ArticuloWiki articulo, CancellationToken cancellationToken = default);

    Task EliminarArticuloAsync(string id, CancellationToken cancellationToken = default);
}
