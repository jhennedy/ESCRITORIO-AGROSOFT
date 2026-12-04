using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Territory;

/// <summary>Calendario y Tareas (Calendario.tsx).</summary>
public class CalendarioViewModelTests
{
    private sealed record Contexto(CalendarioViewModel Pagina, DialogService Dialogos, Notificador Avisos, DemoTareasService Datos);

    private static async Task<Contexto> CrearAsync(Rol rol)
    {
        var datos = new DemoTareasService();
        var dialogos = new DialogService();
        var avisos = new Notificador();
        var pagina = new CalendarioViewModel(datos, Sesiones.Con(rol), new PermissionService(), avisos, dialogos);
        await pagina.CargarAsync();
        return new(pagina, dialogos, avisos, datos);
    }

    [Theory]
    [InlineData(Rol.Administrador, true, true, true)]
    [InlineData(Rol.Tecnico, true, true, false)]
    [InlineData(Rol.Aprendiz, false, false, false)]
    public async Task Permisos_SiguenElModuloTerritorio(Rol rol, bool crear, bool editar, bool eliminar)
    {
        var c = await CrearAsync(rol);

        Assert.Equal((crear, editar, eliminar), (c.Pagina.PuedeCrear, c.Pagina.PuedeEditar, c.Pagina.PuedeEliminar));
    }

    [Fact]
    public async Task Indicadores_CuentanPorEstado()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(["3", "1", "1", "1"], c.Pagina.Indicadores.Select(i => i.Cantidad));
        Assert.Equal(["Pendiente", "En progreso", "Completada", "Vencida"], c.Pagina.Indicadores.Select(i => i.Estilo.Texto));
    }

    [Fact]
    public async Task Mes_AbreEnAgosto2026_ConLosHuecosYTareasDelPrototipo()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal("Agosto 2026", c.Pagina.TituloMes);
        // El 1 de agosto de 2026 es sábado: 6 huecos antes.
        Assert.Equal(6, c.Pagina.Celdas.TakeWhile(d => d.Dia is null).Count());
        Assert.Equal(6 + 31, c.Pagina.Celdas.Count);
        var dia10 = c.Pagina.Celdas.Single(d => d.Dia == 10);
        Assert.True(dia10.EsHoy);
        Assert.Equal(2, dia10.Tareas.Count);
        Assert.Null(dia10.Mas);
    }

    [Fact]
    public async Task Navegacion_SeLimitaAEneroYDiciembre()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        for (var i = 0; i < 12; i++)
        {
            c.Pagina.MesSiguienteCommand.Execute(null);
        }

        Assert.Equal("Diciembre 2026", c.Pagina.TituloMes);
        Assert.False(c.Pagina.MesSiguienteCommand.CanExecute(null));
        Assert.All(c.Pagina.Celdas, d => Assert.Empty(d.Tareas));
    }

    [Fact]
    public async Task Indicador_FiltraLaLista_YSegundoClicLoQuita()
    {
        var c = await CrearAsync(Rol.Aprendiz);
        var vencidas = c.Pagina.Indicadores.Single(i => i.Estado == EstadoTarea.Vencida);

        c.Pagina.AlternarFiltroCommand.Execute(vencidas);

        Assert.Equal(EstadoTarea.Vencida, c.Pagina.FiltroEstado);
        Assert.Equal(["Informe mensual de producción"], c.Pagina.Lista.Select(f => f.Tarea.Titulo));
        Assert.True(c.Pagina.Indicadores.Single(i => i.Estado == EstadoTarea.Vencida).Activo);

        c.Pagina.AlternarFiltroCommand.Execute(c.Pagina.Indicadores.Single(i => i.Estado == EstadoTarea.Vencida));

        Assert.Null(c.Pagina.FiltroEstado);
        Assert.Equal(6, c.Pagina.Lista.Count);
    }

    [Fact]
    public async Task NuevaTarea_ValidaYCreaAlPrincipio()
    {
        var c = await CrearAsync(Rol.Tecnico);
        c.Pagina.NuevaTareaCommand.Execute(null);
        var formulario = Assert.IsType<TareaFormularioViewModel>(c.Dialogos.Actual);
        Assert.Equal(("Nueva Tarea", "Todas", "Andrés Torres", "08:00"), (formulario.TituloModal, formulario.Unidad, formulario.Responsable, formulario.Hora));

        formulario.Hora = "25:99";
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.NotNull(formulario.ErrorTitulo);
        Assert.NotNull(formulario.ErrorHora);
        Assert.Same(formulario, c.Dialogos.Actual);

        formulario.Titulo = "Riego de prueba";
        formulario.Hora = "6:30";
        formulario.Fecha = new DateTime(2026, 8, 20);
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(c.Dialogos.Actual);
        Assert.Equal("Riego de prueba", c.Pagina.Lista[0].Tarea.Titulo);
        Assert.Equal(new TimeOnly(6, 30), c.Pagina.Lista[0].Tarea.Hora);
        Assert.Single(c.Pagina.Celdas.Single(d => d.Dia == 20).Tareas);
        Assert.Equal("Tarea creada correctamente", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task EditarDesdeElDetalle_CierraElDetalleYActualiza()
    {
        var c = await CrearAsync(Rol.Administrador);
        var tarea = c.Pagina.Lista.Single(f => f.Tarea.Id == "3").Tarea;
        c.Pagina.VerTareaCommand.Execute(tarea);
        var detalle = Assert.IsType<DetalleTareaViewModel>(c.Dialogos.Actual);

        detalle.EditarCommand.Execute(null);
        var formulario = Assert.IsType<TareaFormularioViewModel>(c.Dialogos.Actual);
        Assert.Equal("Editar Tarea", formulario.TituloModal);
        formulario.Estado = EstadoTarea.Completada;
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(c.Dialogos.Actual);
        Assert.Equal(EstadoTarea.Completada, c.Pagina.Lista.Single(f => f.Tarea.Id == "3").Tarea.Estado);
        Assert.Equal("2", c.Pagina.Indicadores.Single(i => i.Estado == EstadoTarea.Completada).Cantidad);
        Assert.Equal("Tarea actualizada correctamente", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task EliminarDesdeElDetalle_PideConfirmacionYCierraAmbos()
    {
        var c = await CrearAsync(Rol.Administrador);
        c.Pagina.VerTareaCommand.Execute(c.Pagina.Lista[0].Tarea);
        var detalle = Assert.IsType<DetalleTareaViewModel>(c.Dialogos.Actual);

        var eliminando = detalle.EliminarCommand.ExecuteAsync(null);
        var confirmacion = Assert.IsType<ConfirmacionViewModel>(c.Dialogos.Actual);
        Assert.Equal("¿Eliminar tarea?", confirmacion.Titulo);
        confirmacion.ConfirmarCommand.Execute(null);
        await eliminando;

        Assert.Null(c.Dialogos.Actual);
        Assert.Equal(5, c.Pagina.Lista.Count);
        Assert.Equal("Tarea eliminada", c.Avisos.Mensaje);
    }

    [Fact]
    public async Task ElTecnicoNoPuedeEliminar_YElAprendizNoEdita()
    {
        var tecnico = await CrearAsync(Rol.Tecnico);
        await tecnico.Pagina.EliminarTareaCommand.ExecuteAsync(tecnico.Pagina.Lista[0].Tarea);
        Assert.Null(tecnico.Dialogos.Actual);

        var aprendiz = await CrearAsync(Rol.Aprendiz);
        aprendiz.Pagina.EditarTareaCommand.Execute(aprendiz.Pagina.Lista[0].Tarea);
        aprendiz.Pagina.NuevaTareaCommand.Execute(null);
        Assert.Null(aprendiz.Dialogos.Actual);
    }
}
