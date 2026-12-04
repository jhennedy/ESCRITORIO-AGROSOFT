using Agrosoft.Core.Activities;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Activities.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Activities;
using Agrosoft.Infrastructure.Finance;
using Agrosoft.Infrastructure.Inventory;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Activities;

/// <summary>Actividades de campo (Actividades.tsx).</summary>
public class ActividadesViewModelTests
{
    private sealed class SelectorFalso(string? ruta = null) : ISelectorArchivos
    {
        public string? SeleccionarImagen() => ruta;

        public string? GuardarComo(string nombreSugerido, string filtro) => null;
    }

    private sealed record Contexto(
        ActividadesViewModel Pagina, DemoActividadesService Datos, DemoReservasInventarioService Reservas, DemoFinanzasService Finanzas,
        DialogService Dialogos, Notificador Notificador);

    private static async Task<Contexto> CrearAsync(Rol rol, object? parametro = null, string? cultivoActivo = null, string? foto = null)
    {
        var datos = new DemoActividadesService();
        var reservas = new DemoReservasInventarioService();
        var finanzas = new DemoFinanzasService(DemoFinanzasService.TransaccionesPrototipo);
        var dialogos = new DialogService();
        var notificador = new Notificador();
        var contexto = new ContextoCultivoService(new DemoTerritorioService());
        if (cultivoActivo is not null)
        {
            await contexto.SeleccionarAsync(cultivoActivo);
        }

        var pagina = new ActividadesViewModel(
            datos, reservas, finanzas, Sesiones.Con(rol), new PermissionService(), dialogos, notificador, contexto, new SelectorFalso(foto));
        pagina.Inicializar(PageKey.Actividades, parametro);
        await pagina.CargarAsync();
        return new(pagina, datos, reservas, finanzas, dialogos, notificador);
    }

    [Fact]
    public async Task Tabla_PaginaDeCincoConFormatoDelPrototipo()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(5, c.Pagina.Filas.Count);
        Assert.Equal("Mostrando 5 de 7 actividades", c.Pagina.TextoPaginacion);
        var primera = c.Pagina.Filas[0];
        Assert.Equal(("09 ago 2026", "Pancoger · Lote 1", "Completada", "$ 118.400,00"), (primera.Fecha, primera.Ubicacion, primera.Estado.Texto, primera.Costo));
        Assert.False(c.Pagina.PaginaAnteriorCommand.CanExecute(null));

        c.Pagina.PaginaSiguienteCommand.Execute(null);

        Assert.Equal(["6", "7"], c.Pagina.Filas.Select(f => f.Actividad.Id));
        Assert.False(c.Pagina.PaginaSiguienteCommand.CanExecute(null));
    }

    [Fact]
    public async Task Permisos_PorRol()
    {
        var admin = await CrearAsync(Rol.Administrador);
        var tecnico = await CrearAsync(Rol.Tecnico);
        var aprendiz = await CrearAsync(Rol.Aprendiz);

        Assert.Equal((true, true, true), (admin.Pagina.PuedeCrear, admin.Pagina.PuedeEditar, admin.Pagina.PuedeAprobar));
        Assert.Equal((true, true, false), (tecnico.Pagina.PuedeCrear, tecnico.Pagina.PuedeEditar, tecnico.Pagina.PuedeAprobar));
        Assert.Equal((false, false, false), (aprendiz.Pagina.PuedeCrear, aprendiz.Pagina.PuedeEditar, aprendiz.Pagina.PuedeAprobar));

        await aprendiz.Pagina.RegistrarCommand.ExecuteAsync(null);
        Assert.Null(aprendiz.Dialogos.Actual);
    }

    [Fact]
    public async Task Filtros_PorTipoCultivoYEstado()
    {
        var c = await CrearAsync(Rol.Tecnico);

        c.Pagina.FiltroTipo = "Siembra";
        Assert.Equal(["2", "5", "6"], c.Pagina.Filas.Select(f => f.Actividad.Id));

        c.Pagina.FiltroCultivo = "Maíz";
        Assert.Equal(["6"], c.Pagina.Filas.Select(f => f.Actividad.Id));

        c.Pagina.FiltroTipo = ActividadesViewModel.Todos;
        c.Pagina.FiltroCultivo = ActividadesViewModel.Todos;
        c.Pagina.FiltroEstado = nameof(EstadoActividad.EnProgreso);
        Assert.Equal(["3", "4"], c.Pagina.Filas.Select(f => f.Actividad.Id));

        c.Pagina.FiltroCultivo = "Pepino";
        Assert.True(c.Pagina.SinResultados);
        Assert.Equal("No se encontraron actividades", c.Pagina.TituloVacio);
    }

    [Fact]
    public async Task ConCultivoActivo_SoloSusActividades()
    {
        var c = await CrearAsync(Rol.Tecnico, cultivoActivo: "crop-2");

        Assert.Equal(["6", "7"], c.Pagina.Filas.Select(f => f.Actividad.Id));

        await c.Pagina.RegistrarCommand.ExecuteAsync(null);
        var formulario = Assert.IsType<ActividadFormularioViewModel>(c.Dialogos.Actual);
        Assert.True(formulario.Bloqueado);
        Assert.Equal(("Lote 1", "Maíz"), (formulario.Lote, formulario.CultivoNombre));
    }

    [Fact]
    public async Task Calendario_MesDeAgostoYSemana()
    {
        var c = await CrearAsync(Rol.Aprendiz);
        c.Pagina.Vista = VistaActividades.Calendario;

        Assert.Equal("Agosto de 2026", c.Pagina.TituloCalendario);
        Assert.Equal(42, c.Pagina.Dias.Count);
        Assert.Equal(new DateOnly(2026, 7, 27), c.Pagina.Dias[0].Fecha);
        Assert.True(c.Pagina.Dias[0].FueraDeMes);
        Assert.Equal(["3", "4"], c.Pagina.Dias.Single(d => d.Fecha == new DateOnly(2026, 8, 10)).Actividades.Select(a => a.Actividad.Id));

        c.Pagina.PeriodoSiguienteCommand.Execute(null);
        Assert.Equal("Septiembre de 2026", c.Pagina.TituloCalendario);

        c.Pagina.Rango = RangoCalendario.Semana;
        Assert.Equal(7, c.Pagina.Dias.Count);
        Assert.Equal("Semana 3–9 de agosto", c.Pagina.TituloCalendario);
        Assert.Equal(3, c.Pagina.Dias.Sum(d => d.Actividades.Count));
    }

    [Fact]
    public async Task Registrar_ValidaYReservaEnInventario()
    {
        var c = await CrearAsync(Rol.Tecnico);
        await c.Pagina.RegistrarCommand.ExecuteAsync(null);
        var formulario = Assert.IsType<ActividadFormularioViewModel>(c.Dialogos.Actual);

        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Completa el nombre, lote, cultivo y fecha de la actividad.", formulario.Error);

        formulario.Nombre = "Riego de apoyo";
        formulario.Lote = "Lote 2";
        formulario.CultivoNombre = "Lechuga";
        formulario.Fecha = new DateTime(2026, 8, 12);
        formulario.FilasInsumos[0].Cantidad = "999999";
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Una cantidad reservada supera la disponibilidad del inventario.", formulario.Error);

        formulario.FilasInsumos[0].Cantidad = "500";
        formulario.Responsables[0].Horas = "2";
        formulario.Responsables[0].PrecioHora = "9000";
        Assert.Equal("$ 18.000,00", formulario.TotalManoObra);
        Assert.False(formulario.QuitarResponsableCommand.CanExecute(formulario.Responsables[0]));
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Null(c.Dialogos.Actual);
        Assert.Equal("Actividad registrada y reservas creadas en Inventario", c.Notificador.Mensaje);
        Assert.Equal("Mostrando 5 de 8 actividades", c.Pagina.TextoPaginacion);
        var creada = (await c.Datos.ObtenerActividadesAsync()).Single(a => a.Nombre == "Riego de apoyo");
        Assert.Equal((18000m, "Laura Gómez"), (creada.Costo, creada.Responsable));
        var reserva = (await c.Reservas.ObtenerReservasInsumosAsync()).Single(r => r.ActividadId == creada.Id);
        Assert.Equal(("Fungicida cúprico", 500d), (reserva.Nombre, reserva.Reservado));
        var fungicida = (await c.Datos.ObtenerInsumosReservablesAsync()).Single(i => i.ItemId == "in-1");
        Assert.Equal(15000, fungicida.Disponible);
    }

    [Fact]
    public async Task Detalle_DesdeInventarioYVolverInterno()
    {
        var c = await CrearAsync(Rol.Administrador, parametro: "1");

        var detalle = Assert.IsType<DetalleActividadViewModel>(c.Pagina.Detalle);
        Assert.True(c.Pagina.PuedeVolverInterno);
        Assert.Equal("Deshierba y aporque", detalle.TituloPagina);
        Assert.Equal("Mantenimiento · Deshierba · Pancoger · Lote 1", detalle.Subtitulo);
        Assert.Equal(["AT", "LG"], detalle.Asignados.Select(a => a.Iniciales));
        Assert.Equal("$ 118.400,00", detalle.Costos[^1].Valor);
        Assert.Equal("6,5 horas", detalle.Hechos.Single(h => h.Key == "Horas de actividad").Value);
        Assert.Equal(4, detalle.Historial.Count);

        detalle.Pestana = PestanaActividad.Insumos;
        Assert.Equal("Insumos · Deshierba y aporque", detalle.TituloPagina);

        c.Pagina.VolverInterno();
        Assert.Equal(PestanaActividad.Resumen, detalle.Pestana);
        c.Pagina.VolverInterno();
        Assert.Null(c.Pagina.Detalle);
        Assert.False(c.Pagina.PuedeVolverInterno);
    }

    [Fact]
    public async Task CambiarEstado_CompletarRegistraEgresoYLiberaReservas()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Filas.Single(f => f.Actividad.Id == "3"));
        var detalle = c.Pagina.Detalle!;

        detalle.CambiarEstadoCommand.Execute(null);
        var modal = Assert.IsType<CambiarEstadoActividadViewModel>(c.Dialogos.Actual);
        modal.Estado = EstadoActividad.Completada;
        modal.Motivo = "Recorrido terminado";
        await modal.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(("Completada", "Liberadas", "Recorrido terminado"), (detalle.Estado.Texto, detalle.EstadoReservas, detalle.Motivo));
        Assert.Equal("Estado actualizado y registrado en el historial", c.Notificador.Mensaje);
        var egreso = (await c.Finanzas.ObtenerTransaccionesAsync()).Single(t => t.Id == "activity-3");
        Assert.Equal(("Control fitosanitario", 74200m, "ACT-000003"), (egreso.Categoria, egreso.Monto, egreso.Relacionado));
        Assert.Equal(EstadoActividad.Completada, (await c.Datos.ObtenerActividadAsync("3"))!.Estado);
    }

    [Fact]
    public async Task Tecnico_EditaPeroNoCambiaEstado()
    {
        var c = await CrearAsync(Rol.Tecnico, parametro: "2", foto: @"C:\fotos\antes.jpg");
        var detalle = c.Pagina.Detalle!;

        detalle.CambiarEstadoCommand.Execute(null);
        Assert.Null(c.Dialogos.Actual);

        detalle.EditarCommand.Execute(null);
        var editar = Assert.IsType<EditarActividadViewModel>(c.Dialogos.Actual);
        editar.Horas = "9";
        editar.Descripcion = "Trasplante revisado.";
        await editar.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("9 horas", detalle.Hechos.Single(h => h.Key == "Horas de actividad").Value);
        Assert.Equal("Trasplante revisado.", (await c.Datos.ObtenerActividadAsync("2"))!.Descripcion);

        await detalle.CargarFotografiasCommand.ExecuteAsync(null);
        Assert.Equal("antes.jpg", detalle.Evidencias[^1].Leyenda);
        Assert.Equal(["antes.jpg"], (await c.Datos.ObtenerDetalleAsync("2")).EvidenciasCargadas);
    }

    [Fact]
    public async Task Insumos_UsoRealServiciosYReservas()
    {
        var c = await CrearAsync(Rol.Administrador, parametro: "4");
        var detalle = c.Pagina.Detalle!;
        Assert.Equal("$ 101.100,00", detalle.TotalInsumos);

        detalle.AgregarUsoRealCommand.Execute(null);
        var uso = Assert.IsType<UsoRealViewModel>(c.Dialogos.Actual);
        uso.Insumo = "NPK 20-20-20";
        uso.Usado = "4";
        uso.CostoUnitario = "25000";
        uso.GuardarCommand.Execute(null);
        Assert.True(detalle.MostrarGuardarUso);
        Assert.Equal("$ 113.950,00", detalle.TotalInsumos);
        await detalle.GuardarUsoCommand.ExecuteAsync(null);
        Assert.False(detalle.UsoEditado);
        Assert.Equal(4, (await c.Datos.ObtenerDetalleAsync("4")).Insumos[0].Usado);

        detalle.AgregarServicioCommand.Execute(null);
        var servicio = Assert.IsType<ServicioActividadViewModel>(c.Dialogos.Actual);
        servicio.Nombre = "Transporte de solución";
        servicio.Horas = "1";
        servicio.PrecioHora = "12000";
        servicio.GuardarCommand.Execute(null);
        Assert.Equal(2, detalle.Servicios.Count);
        Assert.Equal("Sin asignar", detalle.Servicios[^1].Proveedor);

        await detalle.AgregarReservaInsumoCommand.ExecuteAsync(null);
        var reserva = Assert.IsType<NuevaReservaViewModel>(c.Dialogos.Actual);
        reserva.ItemId = "in-5";
        reserva.Cantidad = "10";
        reserva.GuardarCommand.Execute(null);
        Assert.Equal("La cantidad supera el disponible del inventario.", reserva.Error);
        reserva.ItemId = "in-3";
        reserva.GuardarCommand.Execute(null);
        Assert.Equal(3, detalle.Insumos.Count);
        Assert.True(detalle.MostrarGuardarReservas);
        await detalle.GuardarReservasCommand.ExecuteAsync(null);
        Assert.Contains(await c.Reservas.ObtenerReservasInsumosAsync(), r => r.ActividadId == "4" && r.Nombre == "Herbicida orgánico");
    }
}
