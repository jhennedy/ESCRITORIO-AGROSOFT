using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Users.ViewModels;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Users;

namespace Agrosoft.Desktop.Tests.Modules.Users;

/// <summary>Usuarios y Programas (Usuarios.tsx y TabProgramas de Formacion.tsx).</summary>
public class UsuariosViewModelTests
{
    private static async Task<(UsuariosViewModel Pagina, DialogService Dialogos)> CrearAsync(Rol rol = Rol.Administrador)
    {
        var dialogos = new DialogService();
        var pagina = new UsuariosViewModel(new DemoUsuariosService(), Sesiones.Con(rol), dialogos, new Notificador());
        await pagina.CargarAsync();
        return (pagina, dialogos);
    }

    [Fact]
    public async Task SoloElAdministrador_GestionaUsuarios()
    {
        var (pagina, _) = await CrearAsync(Rol.Tecnico);

        Assert.False(pagina.EsAdministrador);
        Assert.Empty(pagina.Filas);
    }

    [Fact]
    public async Task Tabla_FiltraPorBusquedaRolYEstado()
    {
        var (pagina, _) = await CrearAsync();

        Assert.Equal(6, pagina.Filas.Count);
        Assert.Equal(("CM", "Administrador", "Sin programa", "Sin ficha", "Desactivar"),
            (pagina.Filas[0].Iniciales, pagina.Filas[0].Rol, pagina.Filas[0].Programa, pagina.Filas[0].Ficha, pagina.Filas[0].AccionEstado));

        pagina.FiltroRol = nameof(Rol.Tecnico);
        Assert.Equal(3, pagina.Filas.Count);
        Assert.Equal("Encargado Técnico", pagina.Filas[0].Rol);
        pagina.FiltroEstado = "inactivo";
        Assert.Equal(["Sandra López"], pagina.Filas.Select(f => f.NombreCompleto));

        pagina.FiltroRol = pagina.FiltroEstado = UsuariosViewModel.Todos;
        pagina.Busqueda = "diego.h";
        Assert.Equal(["Diego Hernández"], pagina.Filas.Select(f => f.NombreCompleto));
    }

    [Fact]
    public async Task CrearUsuario_ExigeLosObligatoriosYQuedaActivo()
    {
        var (pagina, _) = await CrearAsync();
        pagina.CrearUsuarioCommand.Execute(null);
        Assert.Equal(VistaUsuarios.CrearUsuario, pagina.Vista);

        var formulario = pagina.NuevoUsuario;
        await formulario.GuardarCommand.ExecuteAsync(null);
        Assert.NotNull(formulario.Error);

        formulario.Nombre = "Luisa";
        formulario.Apellido = "Martínez";
        formulario.Correo = "luisa.m@agrosoft.co";
        formulario.Identificacion = "1023456700";
        formulario.Programa = "Técnico en Producción Agropecuaria";
        Assert.Equal("2754320", formulario.IdFicha);
        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(VistaUsuarios.Lista, pagina.Vista);
        var nueva = pagina.Filas[0];
        Assert.Equal(("Luisa Martínez", "Aprendiz", "Ficha 2754320", "Sin ingreso", "Activo"),
            (nueva.NombreCompleto, nueva.Rol, nueva.Ficha, nueva.UltimoAcceso, nueva.Estado));
    }

    [Fact]
    public async Task EditarUsuario_YCambiarEstado()
    {
        var (pagina, dialogos) = await CrearAsync();

        pagina.EditarUsuarioCommand.Execute(pagina.Filas[2]);
        var editar = Assert.IsType<UsuarioFormularioViewModel>(dialogos.Actual);
        editar.Rol = Rol.Tecnico;
        await editar.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Encargado Técnico", pagina.Filas[2].Rol);

        var cambio = pagina.CambiarEstadoCommand.ExecuteAsync(pagina.Filas[5]);
        var confirmacion = Assert.IsType<ConfirmacionViewModel>(dialogos.Actual);
        Assert.Equal(("Activar usuario", "¿Estás seguro de que deseas activar a Sandra López?"), (confirmacion.Titulo, confirmacion.Mensaje));
        confirmacion.ConfirmarCommand.Execute(null);
        await cambio;
        Assert.Equal("Activo", pagina.Filas[5].Estado);
    }

    [Fact]
    public async Task Programas_FiltranSeCreanSeEditanYSeEliminan()
    {
        var (pagina, dialogos) = await CrearAsync();
        pagina.Seccion = SeccionUsuarios.Programas;

        Assert.Equal(4, pagina.Programas.Count);
        Assert.Equal("Ficha 2854791 · Tecnólogo · 2026-01-15 a 2027-06-30 · 28 aprendices", pagina.Programas[0].Detalle);
        pagina.FiltroEstadoPrograma = "finalizado";
        Assert.Equal(2, pagina.Programas.Count);
        pagina.FiltroEstadoPrograma = UsuariosViewModel.Todos;
        pagina.BusquedaPrograma = "2754320";
        Assert.Single(pagina.Programas);
        pagina.BusquedaPrograma = string.Empty;

        pagina.CrearProgramaCommand.Execute(null);
        var nuevo = pagina.NuevoPrograma;
        nuevo.NumeroFicha = "3001122";
        nuevo.Nombre = "Técnico en Cultivos Agrícolas";
        nuevo.FechaInicio = new DateTime(2026, 2, 1);
        nuevo.FechaFin = new DateTime(2027, 2, 1);
        nuevo.Aprendices = "25";
        await nuevo.GuardarCommand.ExecuteAsync(null);
        Assert.Equal(("Técnico en Cultivos Agrícolas", "En ejecución"), (pagina.Programas[0].Nombre, pagina.Programas[0].Estado.Texto));

        pagina.EditarProgramaCommand.Execute(pagina.Programas[0]);
        var editar = Assert.IsType<ProgramaFormularioViewModel>(dialogos.Actual);
        Assert.Equal(("Editar Programa", "Guardar cambios"), (editar.TituloModal, editar.TextoGuardar));
        editar.EnEjecucion = false;
        await editar.GuardarCommand.ExecuteAsync(null);
        Assert.Equal("Finalizado", pagina.Programas[0].Estado.Texto);

        var eliminar = pagina.EliminarProgramaCommand.ExecuteAsync(pagina.Programas[0]);
        Assert.IsType<ConfirmacionViewModel>(dialogos.Actual).ConfirmarCommand.Execute(null);
        await eliminar;
        Assert.Equal(4, pagina.Programas.Count);
    }
}
