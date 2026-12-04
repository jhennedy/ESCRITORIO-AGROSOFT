using Agrosoft.Core.Wiki;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Wiki.ViewModels;

/// <summary>Datos capturados en el modal del artículo.</summary>
public sealed record ArticuloFormulario(string Titulo, string Categoria, string Resumen, string Contenido, bool Publicado);

/// <summary>
/// Modal "Nuevo artículo" / "Editar artículo" (WikiAgronomica.tsx, 640 px): título, categoría, resumen y contenido
/// obligatorios, y la casilla "Publicar artículo".
/// </summary>
public sealed partial class ArticuloFormularioViewModel : DialogoViewModel
{
    private readonly ArticuloWiki? _original;
    private readonly Func<ArticuloWiki?, ArticuloFormulario, Task> _alGuardar;

    public ArticuloFormularioViewModel(IReadOnlyList<string> categorias, ArticuloWiki? original, Func<ArticuloWiki?, ArticuloFormulario, Task> alGuardar)
    {
        Categorias = categorias;
        _original = original;
        _alGuardar = alGuardar;
        Titulo = original?.Titulo ?? string.Empty;
        Categoria = original?.Categoria ?? categorias.FirstOrDefault() ?? "Cultivos";
        Resumen = original?.Resumen ?? string.Empty;
        Contenido = original?.Contenido ?? string.Empty;
        Publicado = original?.Publicado ?? true;
    }

    public override double Ancho => 640;

    public IReadOnlyList<string> Categorias { get; }

    public string TituloModal => _original is null ? "Nuevo artículo" : "Editar artículo";

    public string TextoGuardar => _original is null ? "Publicar artículo" : "Guardar cambios";

    [ObservableProperty]
    public partial string Titulo { get; set; }

    [ObservableProperty]
    public partial string Categoria { get; set; }

    [ObservableProperty]
    public partial string Resumen { get; set; }

    [ObservableProperty]
    public partial string Contenido { get; set; }

    [ObservableProperty]
    public partial bool Publicado { get; set; }

    [ObservableProperty]
    public partial string? ErrorTitulo { get; private set; }

    [ObservableProperty]
    public partial string? ErrorResumen { get; private set; }

    [ObservableProperty]
    public partial string? ErrorContenido { get; private set; }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        const string requerido = "Completa este campo.";
        ErrorTitulo = string.IsNullOrWhiteSpace(Titulo) ? requerido : null;
        ErrorResumen = string.IsNullOrWhiteSpace(Resumen) ? requerido : null;
        ErrorContenido = string.IsNullOrWhiteSpace(Contenido) ? requerido : null;
        if (ErrorTitulo is not null || ErrorResumen is not null || ErrorContenido is not null)
        {
            return;
        }

        await _alGuardar(_original, new ArticuloFormulario(Titulo.Trim(), Categoria, Resumen.Trim(), Contenido, Publicado));
        Cerrar();
    }
}
