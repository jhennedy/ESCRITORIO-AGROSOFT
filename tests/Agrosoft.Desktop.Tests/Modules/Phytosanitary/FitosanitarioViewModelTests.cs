using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Phytosanitary.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Phytosanitary;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Phytosanitary;

/// <summary>Contingencias, Tratamientos y Aprobaciones (Incidencias.tsx y Tratamientos.tsx).</summary>
public class FitosanitarioViewModelTests
{
    private sealed record Contexto(DemoFitosanitarioService Datos, DialogService Dialogos, NavegacionRegistrada Navegacion, ContextoCultivoService Cultivo, Notificador Notificador);

    private static Contexto Nuevo() => new(new DemoFitosanitarioService(), new DialogService(), new NavegacionRegistrada(),
        new ContextoCultivoService(new DemoTerritorioService()), new Notificador());

    private static async Task<ContingenciasViewModel> ContingenciasAsync(Contexto c, Rol rol)
    {
        var pagina = new ContingenciasViewModel(c.Datos, Sesiones.Con(rol), new PermissionService(), c.Navegacion, c.Dialogos, c.Notificador, c.Cultivo);
        await pagina.CargarAsync();
        return pagina;
    }

    private static async Task<TratamientosViewModel> TratamientosAsync(Contexto c, SessionService sesion, object? parametro = null)
    {
        var pagina = new TratamientosViewModel(c.Datos, sesion, new PermissionService(), c.Navegacion, c.Dialogos, c.Notificador, c.Cultivo);
        pagina.Inicializar(PageKey.Tratamientos, parametro);
        await pagina.CargarAsync();
        return pagina;
    }

    [Theory]
    [InlineData(Rol.Administrador, true, true, true)]
    [InlineData(Rol.Tecnico, true, true, false)]
    [InlineData(Rol.Aprendiz, false, false, false)]
    public async Task Contingencias_PermisosYResumen(Rol rol, bool crear, bool editar, bool eliminar)
    {
        var pagina = await ContingenciasAsync(Nuevo(), rol);

        Assert.Equal((crear, editar, eliminar), (pagina.PuedeCrear, pagina.PuedeEditar, pagina.PuedeEliminar));
        Assert.Equal([6, 3, 1, 1], pagina.Resumen.Select(r => r.Value));
        Assert.Equal(("Plaga · 2026-08-05", "Gravedad Alta", "Activa"), (pagina.Tarjetas[0].Encabezado, pagina.Tarjetas[0].Gravedad, pagina.Tarjetas[0].Estado));
    }

    [Fact]
    public async Task Contingencias_ConCultivoActivo_SoloLasDelCultivo()
    {
        var c = Nuevo();
        await c.Cultivo.SeleccionarAsync("crop-2");
        var pagina = await ContingenciasAsync(c, Rol.Tecnico);

        Assert.Equal(["Gusano cogollero"], pagina.Tarjetas.Select(t => t.Nombre));
        pagina.RegistrarCommand.Execute(null);
        Assert.True(pagina.Formulario.Bloqueado);
        Assert.Equal(("Pancoger", "Maíz"), (pagina.Formulario.Unidad, pagina.Formulario.CultivoAfectado));
    }

    [Fact]
    public async Task RegistrarContingencia_ExigeDescripcionYDeriveElTipo()
    {
        var c = Nuevo();
        var pagina = await ContingenciasAsync(c, Rol.Administrador);
        pagina.RegistrarCommand.Execute(null);

        await pagina.GuardarRegistroCommand.ExecuteAsync(null);
        Assert.Equal("Escribe la descripción de la contingencia", c.Notificador.Mensaje);
        Assert.Equal(VistaContingencias.Registrar, pagina.Vista);

        pagina.Formulario.Epa = "Mildiu";
        pagina.Formulario.Descripcion = "Manchas en hojas.";
        await pagina.GuardarRegistroCommand.ExecuteAsync(null);

        Assert.Equal(VistaContingencias.Lista, pagina.Vista);
        var nueva = pagina.Tarjetas[0].Contingencia;
        Assert.Equal(("Mildiu", "Enfermedad", "Carlos Mendoza"), (nueva.Nombre, nueva.Tipo, nueva.Responsable));
    }

    [Fact]
    public async Task DetalleContingencia_CambiaElEstado_YEliminar()
    {
        var c = Nuevo();
        var pagina = await ContingenciasAsync(c, Rol.Administrador);

        pagina.VerDetalleCommand.Execute(pagina.Tarjetas[0]);
        var detalle = Assert.IsType<DetalleContingenciaViewModel>(c.Dialogos.Actual);
        Assert.Equal("CONTINGENCIA #1", detalle.Codigo);
        Assert.False(detalle.AplicarCommand.CanExecute(null));
        detalle.NuevoEstado = EstadoContingencia.Resuelta;
        await detalle.AplicarCommand.ExecuteAsync(null);
        Assert.Equal("Resuelta", pagina.Tarjetas[0].Estado);

        var eliminar = pagina.EliminarCommand.ExecuteAsync(pagina.Tarjetas[0]);
        Assert.IsType<ConfirmacionViewModel>(c.Dialogos.Actual).ConfirmarCommand.Execute(null);
        await eliminar;
        Assert.Equal(5, pagina.Tarjetas.Count);
    }

    [Fact]
    public async Task Tratamientos_FiltrosYTextos()
    {
        var pagina = await TratamientosAsync(Nuevo(), Sesiones.Con(Rol.Administrador));

        Assert.Equal(6, pagina.Filas.Count);
        var primera = pagina.Filas[0];
        Assert.Equal(("Pancoger · Lote 1", "Fríjol · Sublote 1A", "En ejecución", "Por aprobar", "$ 86.400,00"),
            (primera.Ubicacion, primera.CultivoSublote, primera.Estado.Texto, primera.Aprobacion.Texto, primera.Costo));
        pagina.FiltroAprobacion = nameof(AprobacionTratamiento.Pendiente);
        Assert.Equal(2, pagina.Filas.Count);
        pagina.FiltroMetodo = "Aspersión foliar";
        Assert.Equal(["2"], pagina.Filas.Select(f => f.Tratamiento.Id));
    }

    [Fact]
    public async Task Aprobaciones_ElAdministradorApruebaConObservaciones()
    {
        var c = Nuevo();
        var pagina = await TratamientosAsync(c, Sesiones.Con(Rol.Administrador), "aprobaciones");

        Assert.Equal(SeccionTratamientos.Aprobaciones, pagina.Seccion);
        Assert.True(pagina.PuedeAprobar);
        Assert.Equal(2, pagina.Aprobaciones.Count);
        pagina.Aprobaciones[0].Observaciones = "Revisar la dosis.";
        await pagina.AprobarCommand.ExecuteAsync(pagina.Aprobaciones[0]);

        Assert.Single(pagina.Aprobaciones);
        var aprobado = (await c.Datos.ObtenerTratamientosAsync()).Single(t => t.Id == "1");
        Assert.Equal((AprobacionTratamiento.Aprobado, "Carlos Mendoza", "Revisar la dosis."), (aprobado.Aprobacion, aprobado.DecididoPor, aprobado.Observaciones));
    }

    [Fact]
    public async Task Tecnico_RegistraEsperaAprobacionYCorrigeElRechazo()
    {
        var c = Nuevo();
        var tecnico = new SessionService();
        tecnico.Iniciar(new Core.Auth.SesionUsuario(
            new Usuario("2", "Laura", "Gómez", "tecnico@agrosoft.co", "", "", Rol.Tecnico, EstadoUsuario.Activo), null, null, true));
        var pagina = await TratamientosAsync(c, tecnico);
        Assert.False(pagina.PuedeAprobar);
        Assert.Empty(pagina.Aprobaciones);

        pagina.RegistrarCommand.Execute(null);
        await pagina.GuardarCommand.ExecuteAsync(null);
        Assert.NotNull(pagina.Formulario.Error);
        pagina.Formulario.Nombre = "Control de trips";
        pagina.Formulario.Producto = "Spinosad";
        pagina.Formulario.Dosis = "100 ml/100 L";
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Tratamiento registrado y enviado a aprobación", c.Notificador.Mensaje);
        var enviado = Assert.Single(pagina.Aprobaciones);
        Assert.Equal((AprobacionTratamiento.Pendiente, 120000m), (enviado.Tratamiento.Aprobacion, enviado.Tratamiento.Costo));
        Assert.StartsWith("Esperando la decisión", enviado.MensajeTecnico);

        // El administrador lo rechaza y el técnico lo corrige.
        await c.Datos.GuardarTratamientoAsync(enviado.Tratamiento with { Aprobacion = AprobacionTratamiento.Rechazado, DecididoPor = "Carlos Mendoza" });
        await pagina.CargarAsync();
        pagina.VerDetalleCommand.Execute(pagina.Aprobaciones[0]);
        var detalle = Assert.IsType<DetalleTratamientoViewModel>(c.Dialogos.Actual);
        Assert.True(detalle.PuedeCorregir);
        detalle.CorregirCommand.Execute(null);
        Assert.Equal(("Corregir tratamiento", "Guardar y volver a enviar", "Control de trips"), (pagina.TituloFormulario, pagina.TextoGuardar, pagina.Formulario.Nombre));
        await pagina.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Tratamiento corregido y enviado a aprobación", c.Notificador.Mensaje);
        Assert.Equal(AprobacionTratamiento.Pendiente, pagina.Aprobaciones[0].Tratamiento.Aprobacion);
    }

    [Fact]
    public async Task Pestanas_NaveganEntreContingenciasYTratamientos()
    {
        var c = Nuevo();
        var contingencias = await ContingenciasAsync(c, Rol.Aprendiz);

        contingencias.IrATratamientosCommand.Execute("aprobaciones");
        Assert.Equal((PageKey.Tratamientos, (object?)"aprobaciones"), (c.Navegacion.Pagina!.Value, c.Navegacion.Parametro));
    }
}
