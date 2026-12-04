using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Territory;

/// <summary>Formularios de lote, sublote y cultivo del detalle de unidad (DetalleUnidad.tsx).</summary>
public class FormulariosTerritorioTests
{
    private static readonly UnidadProductiva Unidad = new(
        "1", "Pancoger", string.Empty, "2", "Laura Gómez", EstadoUnidad.Activa, new DateOnly(2026, 1, 1), 0, 0, 0, 0);

    private static readonly Lote Lote1 = new(
        "lot-1", "1", "Lote 1", EstadoArea.Activo, string.Empty,
        [new(2.9300, -75.2800), new(2.9300, -75.2791), new(2.9306, -75.2791), new(2.9306, -75.2800)],
        6240, new PuntoGeografico(2.9303, -75.27955));

    private static readonly Lote LoteInactivo = Lote1 with { Id = "lot-3", Nombre = "Lote 3", Estado = EstadoArea.Inactivo };

    [Fact]
    public void EditorCoordenadas_CalculaAreaYCentroide_YNoBajaDeTresPuntos()
    {
        var editor = new EditorCoordenadasViewModel(Lote1.Poligono);

        Assert.True(editor.Medida.EsValido);
        Assert.InRange(editor.Medida.AreaM2, 6600, 6750);
        editor.EliminarPuntoCommand.Execute(editor.Puntos[3]);
        Assert.Equal(3, editor.Puntos.Count);
        editor.EliminarPuntoCommand.Execute(editor.Puntos[0]);
        Assert.Equal(3, editor.Puntos.Count);
        Assert.All(editor.Puntos, p => Assert.False(p.PuedeEliminar));

        editor.AgregarPuntoCommand.Execute(null);
        Assert.Equal("P4", editor.Puntos[3].Etiqueta);
        Assert.False(editor.Medida.EsValido);
        editor.Puntos[3].Latitud = "2,9306";
        editor.Puntos[3].Longitud = "-75.2800";
        Assert.True(editor.Medida.EsValido);
    }

    [Fact]
    public async Task Lote_SinNombreNiPoligono_NoGuarda()
    {
        Lote? guardado = null;
        var formulario = new LoteFormularioViewModel(Unidad, null, l => { guardado = l; return Task.CompletedTask; }, () => { });
        formulario.Editor.Puntos[0].Latitud = string.Empty;

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(guardado);
        Assert.Equal("Registrar lote", formulario.Titulo);
        Assert.NotNull(formulario.ErrorNombre);
        Assert.Equal(MensajesPoligono.Incompleto, formulario.ErrorPoligono);
    }

    [Fact]
    public async Task Lote_Editar_ConservaElIdYGuardaElPoligono()
    {
        Lote? guardado = null;
        var formulario = new LoteFormularioViewModel(Unidad, Lote1, l => { guardado = l; return Task.CompletedTask; }, () => { });
        formulario.Nombre = "  Lote norte ";

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Editar lote", formulario.Titulo);
        Assert.NotNull(guardado);
        Assert.Equal(("lot-1", "Lote norte", 4), (guardado.Id, guardado.Nombre, guardado.Poligono.Count));
        Assert.True(guardado.AreaM2 > 0);
    }

    [Fact]
    public void Sublote_SoloLotesActivos_YPuntosInicialesDentroDelLote()
    {
        var formulario = new SubloteFormularioViewModel(Unidad, [Lote1, LoteInactivo], "lot-3", _ => Task.CompletedTask, () => { });

        Assert.Equal(["Lote 1"], formulario.LotesActivos.Select(l => l.Nombre));
        Assert.Equal("lot-1", formulario.LoteId);
        Assert.Equal(4, formulario.Editor.Puntos.Count);
        Assert.Null(formulario.ErrorFuera);
    }

    [Fact]
    public async Task Sublote_ConPuntoFueraDelLote_MuestraElAvisoYNoGuarda()
    {
        Sublote? guardado = null;
        var formulario = new SubloteFormularioViewModel(Unidad, [Lote1], "lot-1", s => { guardado = s; return Task.CompletedTask; }, () => { });
        formulario.Nombre = "Sublote 1C";

        formulario.Editor.Puntos[1].Latitud = "9.5";
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(guardado);
        Assert.Equal(
            "El punto P2 queda fuera del Lote 1. Ajusta su latitud o longitud para que el sublote quede dentro del lote.",
            formulario.ErrorFuera);
    }

    [Fact]
    public void Cultivo_DesdeSubloteGuardado_BloqueaLoteYSublote()
    {
        var sublote = new Sublote("sub-9", "lot-1", "Sublote 1C", EstadoArea.Activo, string.Empty, [], 0, new PuntoGeografico(0, 0));
        var formulario = new CultivoFormularioViewModel(
            Unidad, [Lote1], [sublote], [], "lot-1", "sub-9", new DateOnly(2026, 11, 30), _ => Task.CompletedTask, () => { });

        Assert.True(formulario.Bloqueado);
        Assert.Equal(("lot-1", "sub-9"), (formulario.LoteId, formulario.SubloteId));
        Assert.Equal(["Sin sublote", "Sublote 1C"], formulario.SublotesDisponibles.Select(s => s.Nombre));
        Assert.Equal("Sin asignar", formulario.Encargados[0].NombreCompleto);
        Assert.Equal("$ 0,00", formulario.CostoTotal);
    }

    [Fact]
    public async Task Cultivo_ValidaNombreYFechas()
    {
        Cultivo? guardado = null;
        var formulario = new CultivoFormularioViewModel(
            Unidad, [Lote1], [], [], null, null, new DateOnly(2026, 11, 30), c => { guardado = c; return Task.CompletedTask; }, () => { });
        formulario.FechaFinalizacion = new DateTime(2026, 11, 1);

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(guardado);
        Assert.Equal("Ingresa el nombre del cultivo.", formulario.ErrorNombre);
        Assert.Equal("La finalización no puede ser anterior a la siembra.", formulario.ErrorFechaFinalizacion);

        formulario.Nombre = "Cilantro";
        formulario.FechaFinalizacion = null;
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.NotNull(guardado);
        Assert.Equal(("Cilantro", "Hortalizas", "lot-1", (string?)null, 0m), (guardado.Nombre, guardado.Tipo, guardado.LoteId, guardado.SubloteId, guardado.CostoTotal));
        Assert.Equal(new DateOnly(2026, 11, 30), guardado.FechaSiembra);
    }

    [Fact]
    public async Task Detalle_GuardarSubloteActivo_OfreceCrearCultivo_YElCultivoQuedaEnLaUnidad()
    {
        var datos = new DemoTerritorioService();
        var dialogos = new DialogService();
        var avisos = new Notificador();
        var pagina = new DetalleUnidadViewModel(
            datos, Sesiones.Con(Rol.Tecnico), new PermissionService(), new NavigationService(new PageFactoryNula()),
            avisos, dialogos, new ContextoCultivoService(datos));
        pagina.Inicializar(PageKey.DetalleUnidad, "1");
        await pagina.CargarAsync();
        var sublotesAntes = pagina.Sublotes;

        pagina.AgregarSubloteCommand.Execute(pagina.Filas.First(f => !f.EsSublote));
        var formSublote = Assert.IsType<SubloteFormularioViewModel>(pagina.Subpantalla);
        formSublote.Nombre = "Sublote 1C";
        await formSublote.GuardarCommand.ExecuteAsync(null);

        Assert.Null(pagina.Subpantalla);
        Assert.NotEqual(sublotesAntes, pagina.Sublotes);
        Assert.Contains(pagina.Filas, f => f.Nombre == "Sublote 1C");
        var aviso = Assert.IsType<SubloteGuardadoViewModel>(dialogos.Actual);

        aviso.CrearCultivoCommand.Execute(null);
        var formCultivo = Assert.IsType<CultivoFormularioViewModel>(pagina.Subpantalla);
        Assert.True(formCultivo.Bloqueado);
        formCultivo.Nombre = "Cilantro";
        await formCultivo.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(PestanaDetalleUnidad.Cultivos, pagina.Pestana);
        Assert.Equal("Cilantro", pagina.Tarjetas[0].Nombre);
        Assert.Equal("Lote 1 · Sublote 1C", pagina.Tarjetas[0].Ubicacion);
        Assert.Equal("Cultivo guardado correctamente.", avisos.Mensaje);
    }

    [Fact]
    public async Task Detalle_ElAprendizNoAbreFormularios()
    {
        var datos = new DemoTerritorioService();
        var pagina = new DetalleUnidadViewModel(
            datos, Sesiones.Con(Rol.Aprendiz), new PermissionService(), new NavigationService(new PageFactoryNula()),
            new Notificador(), new DialogService(), new ContextoCultivoService(datos));
        pagina.Inicializar(PageKey.DetalleUnidad, "1");
        await pagina.CargarAsync();
        var lote = pagina.Filas.First(f => !f.EsSublote);

        pagina.AgregarLoteCommand.Execute(null);
        pagina.EditarLoteCommand.Execute(lote);
        pagina.AgregarSubloteCommand.Execute(lote);
        pagina.AgregarCultivoCommand.Execute(null);

        Assert.Null(pagina.Subpantalla);
        Assert.False(lote.PuedeEditarFila);
        Assert.False(lote.PuedeAgregarSublote);
    }

    /// <summary>Estas pruebas no navegan; la fábrica nunca se usa.</summary>
    private sealed class PageFactoryNula : IPageFactory
    {
        public Agrosoft.Desktop.Shared.ViewModels.PageViewModel Crear(PageKey pagina, object? parametro) =>
            throw new NotSupportedException();
    }
}
