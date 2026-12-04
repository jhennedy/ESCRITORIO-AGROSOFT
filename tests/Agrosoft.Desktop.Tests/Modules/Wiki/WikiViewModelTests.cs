using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Wiki.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Wiki;

namespace Agrosoft.Desktop.Tests.Modules.Wiki;

/// <summary>Wiki EPA (WikiAgronomica.tsx).</summary>
public class WikiViewModelTests
{
    private sealed class NavegadorFalso : INavegadorExterno
    {
        public string? Url { get; private set; }

        public void Abrir(string url) => Url = url;
    }

    private static async Task<(WikiViewModel Pagina, DialogService Dialogos, NavegadorFalso Navegador)> CrearAsync(Rol rol)
    {
        var dialogos = new DialogService();
        var navegador = new NavegadorFalso();
        var pagina = new WikiViewModel(new DemoWikiService(), Sesiones.Con(rol), new PermissionService(), dialogos, new Notificador(), navegador);
        pagina.Inicializar(PageKey.Wiki, null);
        await pagina.CargarAsync();
        return (pagina, dialogos, navegador);
    }

    [Theory]
    [InlineData(Rol.Administrador, true, true, true)]
    [InlineData(Rol.Tecnico, true, true, false)]
    [InlineData(Rol.Aprendiz, false, false, false)]
    public async Task Permisos_SegunRol(Rol rol, bool crear, bool editar, bool eliminar)
    {
        var (pagina, _, _) = await CrearAsync(rol);

        Assert.Equal((crear, editar, eliminar), (pagina.PuedeCrear, pagina.PuedeEditar, pagina.PuedeEliminar));
        Assert.Equal(6, pagina.Filas.Count);
        Assert.Equal("Biblioteca de conocimiento agrícola · 6 artículos disponibles", pagina.Subtitulo);
    }

    [Fact]
    public async Task Filtros_YBusqueda()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(["todos", "Tomate", "General", "Hortalizas", "Lechuga"], pagina.OpcionesCultivo.Select(o => o.Key));
        pagina.FiltroCultivo = "General";
        Assert.Equal(["w2", "w6"], pagina.Filas.Select(f => f.Articulo.Id));
        pagina.FiltroCategoria = "Siembra";
        Assert.Equal(["w6"], pagina.Filas.Select(f => f.Articulo.Id));
        pagina.FiltroEstado = "borrador";
        Assert.True(pagina.SinArticulos);

        pagina.FiltroEstado = pagina.FiltroCategoria = pagina.FiltroCultivo = WikiViewModel.Todos;
        pagina.Busqueda = "goteo";
        Assert.Equal(["w2"], pagina.Filas.Select(f => f.Articulo.Id));
    }

    [Fact]
    public async Task Leer_InterpretaElContenido()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Aprendiz);

        pagina.LeerCommand.Execute(pagina.Filas[0]);

        Assert.True(pagina.EnLectura);
        Assert.Equal(new BloqueWiki(TipoBloqueWiki.Titulo, "Introducción"), pagina.Bloques[0]);
        Assert.Contains(new BloqueWiki(TipoBloqueWiki.Lista, "Rotación de cultivos cada ciclo"), pagina.Bloques);
        Assert.Equal("#22DC2626", pagina.EstiloSeleccionado!.ColorTenue);
        pagina.VolverAListaCommand.Execute(null);
        Assert.False(pagina.EnLectura);
    }

    [Fact]
    public async Task Wikipedia_AbreElEnlaceDeLaCategoriaOLaBusqueda()
    {
        var (pagina, _, navegador) = await CrearAsync(Rol.Aprendiz);

        pagina.AbrirWikipediaCommand.Execute(pagina.Filas[0]);
        Assert.Equal("https://es.wikipedia.org/wiki/Plaga", navegador.Url);
        pagina.AbrirWikipediaCommand.Execute(pagina.Filas[1]);
        Assert.StartsWith("https://es.wikipedia.org/wiki/Especial:Buscar?search=Riego%20por%20goteo", navegador.Url);
    }

    [Fact]
    public async Task NuevoArticulo_ValidaYPublicaPrimero()
    {
        var (pagina, dialogos, _) = await CrearAsync(Rol.Tecnico);

        pagina.NuevoCommand.Execute(null);
        var formulario = Assert.IsType<ArticuloFormularioViewModel>(dialogos.Actual);
        Assert.Equal(("Nuevo artículo", "Publicar artículo", "Cultivos", true), (formulario.TituloModal, formulario.TextoGuardar, formulario.Categoria, formulario.Publicado));

        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.NotNull(formulario.ErrorTitulo);
        Assert.Same(formulario, dialogos.Actual);

        formulario.Titulo = "Compostaje";
        formulario.Resumen = "Cómo preparar compost.";
        formulario.Contenido = "## Pasos";
        formulario.Publicado = false;
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(dialogos.Actual);
        Assert.Equal(("Compostaje", "Carlos", false), (pagina.Filas[0].Titulo, pagina.Filas[0].Autor, pagina.Filas[0].Articulo.Publicado));
    }

    [Fact]
    public async Task EditarYEliminar_DesdeLaLectura()
    {
        var (pagina, dialogos, _) = await CrearAsync(Rol.Administrador);

        pagina.LeerCommand.Execute(pagina.Filas[1]);
        pagina.EditarSeleccionadoCommand.Execute(null);
        var formulario = Assert.IsType<ArticuloFormularioViewModel>(dialogos.Actual);
        Assert.Equal(("Editar artículo", "Riego"), (formulario.TituloModal, formulario.Categoria));
        formulario.Titulo = "Riego por goteo";
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Riego por goteo", pagina.Filas[1].Titulo);

        pagina.LeerCommand.Execute(pagina.Filas[1]);
        var eliminar = pagina.EliminarSeleccionadoCommand.ExecuteAsync(null);
        var confirmacion = Assert.IsType<ConfirmacionViewModel>(dialogos.Actual);
        confirmacion.ConfirmarCommand.Execute(null);
        await eliminar;

        Assert.Equal(5, pagina.Filas.Count);
        Assert.DoesNotContain(pagina.Filas, f => f.Articulo.Id == "w2");
    }

    private sealed class WikiConAgroVision : Agrosoft.Core.Wiki.IWikiService
    {
        public IReadOnlyList<string> Categorias { get; } = ["Enfermedades"];

        public Task<IReadOnlyList<Agrosoft.Core.Wiki.ArticuloWiki>> ObtenerArticulosAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agrosoft.Core.Wiki.ArticuloWiki>>(
            [
                new("1", "Manejo de la broca", "Plagas", "General", "Propio", "## Control", "Ana", new DateOnly(2026, 12, 1), true, 0),
                new("av-roya", "Roya del Café", "Enfermedades", "Café", "Ficha externa", "## Síntomas", "AgroVisión · SENA", DateOnly.MinValue, true, 0, SoloLectura: true,
                    FotoUrl: "https://agrovision.sbs/archivos/plagas/roya.jpg"),
            ]);

        public Task<Agrosoft.Core.Wiki.ArticuloWiki> GuardarArticuloAsync(Agrosoft.Core.Wiki.ArticuloWiki articulo, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se debe guardar en esta prueba.");

        public Task EliminarArticuloAsync(string id, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se debe eliminar en esta prueba.");
    }

    [Fact]
    public async Task FichasDeAgroVision_SonDeSoloLectura()
    {
        var pagina = new WikiViewModel(new WikiConAgroVision(), Sesiones.Con(Rol.Administrador), new PermissionService(), new DialogService(), new Notificador(), new NavegadorFalso());
        pagina.Inicializar(PageKey.Wiki, null);
        await pagina.CargarAsync();

        var propia = Assert.Single(pagina.Filas, f => f.Articulo.Id == "1");
        var externa = Assert.Single(pagina.Filas, f => f.Articulo.Id == "av-roya");
        Assert.Equal((true, true), (propia.MostrarEditar, propia.MostrarEliminar));
        Assert.Equal((false, false, "—"), (externa.MostrarEditar, externa.MostrarEliminar, externa.Fecha));
        Assert.Contains(pagina.OpcionesCultivo, o => o.Key == "Café");

        pagina.LeerCommand.Execute(externa);
        Assert.Equal((false, false, "—"), (pagina.PuedeEditarSeleccionado, pagina.PuedeEliminarSeleccionado, pagina.FechaSeleccionado));
        Assert.Equal((true, "https://agrovision.sbs/archivos/plagas/roya.jpg"), (pagina.TieneFotoSeleccionado, pagina.FotoSeleccionado));
        Assert.Equal((true, false), (externa.TieneFoto, propia.TieneFoto));

        // Aunque se intente, no abre el formulario ni pide confirmar (el servicio falso fallaría).
        pagina.EditarCommand.Execute(externa);
        await pagina.EliminarCommand.ExecuteAsync(externa);
    }

    [Fact]
    public async Task Vista_ListaOIconos_SeElige()
    {
        var (pagina, _, _) = await CrearAsync(Rol.Aprendiz);
        pagina.VerComoListaCommand.Execute(null);
        Assert.Equal((true, false), (pagina.VistaLista, pagina.VistaIconos));

        pagina.VerComoIconosCommand.Execute(null);
        Assert.Equal((false, true), (pagina.VistaLista, pagina.VistaIconos));

        // La elección se mantiene al volver a la Wiki mientras la app siga abierta.
        var (otra, _, _) = await CrearAsync(Rol.Aprendiz);
        Assert.True(otra.VistaIconos);
        otra.VerComoListaCommand.Execute(null);
    }
}
