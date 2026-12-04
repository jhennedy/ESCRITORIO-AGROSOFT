using Agrosoft.Core.Auth;
using Agrosoft.Core.Security;
using Agrosoft.Core.Wiki;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Wiki.ViewModels;

/// <summary>Icono y colores de una categoría (CAT_META).</summary>
public sealed record EstiloCategoriaWiki(string Icono, string Color, string Fondo)
{
    /// <summary>Color de la categoría con alfa 0x22 (inicio del degradado de la cabecera del artículo).</summary>
    public string ColorTenue => "#22" + Color[1..];
}

/// <summary>
/// Fila de la tabla de artículos. Editar y Eliminar dependen del rol y de que el artículo no sea de solo lectura
/// (las fichas de AgroVisión no se modifican desde Agrosoft).
/// </summary>
public sealed record FilaArticulo(ArticuloWiki Articulo, bool MostrarEditar = false, bool MostrarEliminar = false)
{
    public string Titulo => Articulo.Titulo;

    public string Subtitulo => $"{Articulo.Categoria} · {Articulo.Cultivo}";

    public string Autor => Articulo.Autor;

    public string Fecha => WikiViewModel.TextoFecha(Articulo);

    public string Lecturas => Articulo.Lecturas.ToString(FormatoCo.Cultura);

    public string Icono => WikiViewModel.Estilo(Articulo.Categoria).Icono;

    /// <summary>Foto de la ficha (AgroVisión); si no hay, se ve el icono de la categoría.</summary>
    public string? Foto => Articulo.FotoUrl;

    public bool TieneFoto => !string.IsNullOrEmpty(Articulo.FotoUrl);

    /// <summary>Colores de la categoría (fondo de la tarjeta cuando no hay foto, en la vista de iconos).</summary>
    public EstiloCategoriaWiki Estilo => WikiViewModel.Estilo(Articulo.Categoria);

    public string Categoria => Articulo.Categoria;

    public bool MostrarEditarOEliminar => MostrarEditar || MostrarEliminar;
}

/// <summary>Tipo de línea del contenido de un artículo (## título, ### subtítulo, **negrita**, - lista, | tabla).</summary>
public enum TipoBloqueWiki
{
    Titulo,
    Subtitulo,
    Negrita,
    Lista,
    Tabla,
    Espacio,
    Parrafo,
}

public sealed record BloqueWiki(TipoBloqueWiki Tipo, string Texto);

/// <summary>
/// Wiki EPA (WikiAgronomica.tsx): búsqueda, filtros por categoría, cultivo y estado, tabla de artículos con
/// Wikipedia / Editar / Eliminar, lectura del artículo y modal "Nuevo artículo" / "Editar artículo".
/// Crear y editar: administrador y encargado técnico; eliminar: administrador.
/// </summary>
public sealed partial class WikiViewModel : PageViewModel
{
    public const string Todos = "todos";

    private static readonly Dictionary<string, EstiloCategoriaWiki> Estilos = new()
    {
        ["Cultivos"] = new("Sprout", "#16A34A", "#DCFCE7"),
        ["Plagas"] = new("Bug", "#DC2626", "#FEE2E2"),
        ["Enfermedades"] = new("FlaskConical", "#9333EA", "#F3E8FF"),
        ["Riego"] = new("Droplets", "#0284C7", "#E0F2FE"),
        ["Fertilización"] = new("Leaf", "#15803D", "#DCFCE7"),
        ["Tratamientos"] = new("FlaskConical", "#EA580C", "#FFEDD5"),
        ["Siembra"] = new("Sun", "#CA8A04", "#FEF9C3"),
        ["Cosecha"] = new("Wheat", "#B45309", "#FEF3C7"),
        ["Buenas prácticas"] = new("BookOpen", "#0891B2", "#E0F2FE"),
    };

    private readonly IWikiService _servicio;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly INavegadorExterno _navegador;
    private readonly string _autor;
    private List<ArticuloWiki> _articulos = [];

    public WikiViewModel(
        IWikiService servicio,
        ISessionService sesion,
        IPermissionService permisos,
        IDialogService dialogos,
        INotificador notificador,
        INavegadorExterno navegador)
        : base(PageCatalog.Obtener(PageKey.Wiki))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _dialogos = dialogos;
        _notificador = notificador;
        _navegador = navegador;
        var usuario = sesion.SesionActual?.Usuario;
        _autor = usuario?.Nombre ?? "Admin";
        var rol = usuario?.Rol;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Wiki, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Wiki, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Wiki, AccionPermiso.Eliminar);
    }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public bool PuedeEditarOEliminar => PuedeEditar || PuedeEliminar;

    /// <summary>FILTER_CATEGORIES ("Buenas prácticas" se muestra como "Buenas Prácticas").</summary>
    public IReadOnlyList<KeyValuePair<string, string>> OpcionesCategoria { get; } =
    [
        new(Todos, "Todas las categorías"),
        new("Plagas", "Plagas"),
        new("Enfermedades", "Enfermedades"),
        new("Siembra", "Siembra"),
        new("Buenas prácticas", "Buenas Prácticas"),
    ];

    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> OpcionesCultivo { get; private set; } = [];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesEstado { get; } =
        [new(Todos, "Todos los estados"), new("publicado", "Publicado"), new("borrador", "Borrador")];

    [ObservableProperty]
    public partial string Busqueda { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FiltroCategoria { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroCultivo { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinArticulos), nameof(Subtitulo))]
    public partial IReadOnlyList<FilaArticulo> Filas { get; private set; } = [];

    public bool SinArticulos => Filas.Count == 0;

    /// <summary>La vista elegida (lista o iconos) se conserva mientras la app esté abierta; no se guarda en la base de datos.</summary>
    private static bool _ultimaVistaIconos;

    /// <summary>Vista de iconos: tarjetas de 3 por fila con la foto grande. Falso = tabla (lista).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VistaLista))]
    public partial bool VistaIconos { get; set; } = _ultimaVistaIconos;

    public bool VistaLista => !VistaIconos;

    partial void OnVistaIconosChanged(bool value) => _ultimaVistaIconos = value;

    [RelayCommand]
    private void VerComoLista() => VistaIconos = false;

    [RelayCommand]
    private void VerComoIconos() => VistaIconos = true;

    public string Subtitulo => $"Biblioteca de conocimiento agrícola · {Filas.Count} artículos disponibles";

    /// <summary>Artículo abierto para leer, o null en la lista.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnLectura), nameof(EstiloSeleccionado), nameof(Bloques), nameof(FechaSeleccionado), nameof(FotoSeleccionado), nameof(TieneFotoSeleccionado),
        nameof(PuedeEditarSeleccionado), nameof(PuedeEliminarSeleccionado), nameof(PuedeEditarOEliminarSeleccionado))]
    public partial ArticuloWiki? Seleccionado { get; private set; }

    public bool EnLectura => Seleccionado is not null;

    public string FechaSeleccionado => Seleccionado is { } a ? TextoFecha(a) : string.Empty;

    public string? FotoSeleccionado => Seleccionado?.FotoUrl;

    public bool TieneFotoSeleccionado => !string.IsNullOrEmpty(Seleccionado?.FotoUrl);

    public bool PuedeEditarSeleccionado => PuedeEditar && Seleccionado is { SoloLectura: false };

    public bool PuedeEliminarSeleccionado => PuedeEliminar && Seleccionado is { SoloLectura: false };

    public bool PuedeEditarOEliminarSeleccionado => PuedeEditarSeleccionado || PuedeEliminarSeleccionado;

    /// <summary>Las fichas de AgroVisión no traen fecha de publicación.</summary>
    public static string TextoFecha(ArticuloWiki articulo) =>
        articulo.Fecha == DateOnly.MinValue ? "—" : FormatoCo.FechaIso(articulo.Fecha);

    public EstiloCategoriaWiki? EstiloSeleccionado => Seleccionado is { } a ? Estilo(a.Categoria) : null;

    public IReadOnlyList<BloqueWiki> Bloques => Seleccionado is { } a ? Interpretar(a.Contenido) : [];

    partial void OnBusquedaChanged(string value) => Filtrar();

    partial void OnFiltroCategoriaChanged(string value) => Filtrar();

    partial void OnFiltroCultivoChanged(string value) => Filtrar();

    partial void OnFiltroEstadoChanged(string value) => Filtrar();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        _articulos = (await _servicio.ObtenerArticulosAsync(cancellationToken)).ToList();
        Construir();
    }

    public static EstiloCategoriaWiki Estilo(string categoria) =>
        Estilos.TryGetValue(categoria, out var estilo) ? estilo : Estilos["Cultivos"];

    /// <summary>WIKIPEDIA_LINKS o búsqueda por título.</summary>
    public static string EnlaceWikipedia(ArticuloWiki articulo) => articulo.Categoria switch
    {
        "Plagas" => "https://es.wikipedia.org/wiki/Plaga",
        "Enfermedades" => "https://es.wikipedia.org/wiki/Patolog%C3%ADa_vegetal",
        _ => $"https://es.wikipedia.org/wiki/Especial:Buscar?search={Uri.EscapeDataString(articulo.Titulo)}",
    };

    /// <summary>Convierte el contenido en bloques igual que el lector del prototipo.</summary>
    public static IReadOnlyList<BloqueWiki> Interpretar(string contenido) =>
        contenido.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(linea =>
        {
            if (linea.StartsWith("## ", StringComparison.Ordinal))
            {
                return new BloqueWiki(TipoBloqueWiki.Titulo, linea[3..]);
            }

            if (linea.StartsWith("### ", StringComparison.Ordinal))
            {
                return new BloqueWiki(TipoBloqueWiki.Subtitulo, linea[4..]);
            }

            if (linea.Length > 4 && linea.StartsWith("**", StringComparison.Ordinal) && linea.EndsWith("**", StringComparison.Ordinal))
            {
                return new BloqueWiki(TipoBloqueWiki.Negrita, linea[2..^2]);
            }

            if (linea.StartsWith("- ", StringComparison.Ordinal))
            {
                return new BloqueWiki(TipoBloqueWiki.Lista, linea[2..]);
            }

            if (linea.StartsWith("| ", StringComparison.Ordinal))
            {
                return new BloqueWiki(TipoBloqueWiki.Tabla, linea);
            }

            return string.IsNullOrWhiteSpace(linea) ? new BloqueWiki(TipoBloqueWiki.Espacio, string.Empty) : new BloqueWiki(TipoBloqueWiki.Parrafo, linea);
        }).ToList();

    [RelayCommand]
    private void Leer(FilaArticulo? fila)
    {
        if (fila is not null)
        {
            Seleccionado = fila.Articulo;
        }
    }

    [RelayCommand]
    private void VolverALista() => Seleccionado = null;

    [RelayCommand]
    private void AbrirWikipedia(FilaArticulo? fila)
    {
        if (fila is not null)
        {
            _navegador.Abrir(EnlaceWikipedia(fila.Articulo));
        }
    }

    [RelayCommand]
    private void Nuevo()
    {
        if (PuedeCrear)
        {
            _dialogos.Abrir(new ArticuloFormularioViewModel(_servicio.Categorias, null, GuardarAsync));
        }
    }

    [RelayCommand]
    private void Editar(FilaArticulo? fila) => AbrirEdicion(fila?.Articulo);

    [RelayCommand]
    private void EditarSeleccionado()
    {
        var articulo = Seleccionado;
        Seleccionado = null;
        AbrirEdicion(articulo);
    }

    [RelayCommand]
    private Task EliminarAsync(FilaArticulo? fila) => ConfirmarEliminarAsync(fila?.Articulo);

    [RelayCommand]
    private Task EliminarSeleccionadoAsync()
    {
        var articulo = Seleccionado;
        Seleccionado = null;
        return ConfirmarEliminarAsync(articulo);
    }

    private void AbrirEdicion(ArticuloWiki? articulo)
    {
        if (PuedeEditar && articulo is { SoloLectura: false })
        {
            _dialogos.Abrir(new ArticuloFormularioViewModel(_servicio.Categorias, articulo, GuardarAsync));
        }
    }

    private async Task ConfirmarEliminarAsync(ArticuloWiki? articulo)
    {
        if (!PuedeEliminar || articulo is null || articulo.SoloLectura
            || !await _dialogos.ConfirmarAsync("¿Eliminar artículo?", "Esta acción no se puede deshacer.", iconoKey: "Trash2"))
        {
            return;
        }

        await _servicio.EliminarArticuloAsync(articulo.Id);
        _articulos.RemoveAll(a => a.Id == articulo.Id);
        Construir();
        _notificador.Mostrar("Artículo eliminado");
    }

    private async Task GuardarAsync(ArticuloWiki? original, ArticuloFormulario datos)
    {
        var articulo = original is null
            ? new ArticuloWiki(string.Empty, datos.Titulo, datos.Categoria, "General", datos.Resumen, datos.Contenido, _autor,
                DateOnly.FromDateTime(DateTime.Today), datos.Publicado, 0)
            : original with { Titulo = datos.Titulo, Categoria = datos.Categoria, Resumen = datos.Resumen, Contenido = datos.Contenido, Publicado = datos.Publicado };
        await _servicio.GuardarArticuloAsync(articulo);
        _articulos = (await _servicio.ObtenerArticulosAsync()).ToList();
        Construir();
        _notificador.Mostrar(original is null ? "Artículo publicado" : "Artículo actualizado");
    }

    private void Construir()
    {
        OpcionesCultivo = [new(Todos, "Todos los cultivos"), .. _articulos.Select(a => a.Cultivo).Distinct().Select(c => new KeyValuePair<string, string>(c, c))];
        Filtrar();
    }

    private void Filtrar()
    {
        var consulta = Busqueda.Trim();
        Filas = _articulos.Where(a =>
                (FiltroCategoria == Todos || a.Categoria == FiltroCategoria)
                && (FiltroCultivo == Todos || a.Cultivo == FiltroCultivo)
                && (FiltroEstado == Todos || (FiltroEstado == "publicado") == a.Publicado)
                && (a.Titulo.Contains(consulta, StringComparison.CurrentCultureIgnoreCase)
                    || a.Resumen.Contains(consulta, StringComparison.CurrentCultureIgnoreCase)))
            .Select(a => new FilaArticulo(a, PuedeEditar && !a.SoloLectura, PuedeEliminar && !a.SoloLectura)).ToList();
    }
}
