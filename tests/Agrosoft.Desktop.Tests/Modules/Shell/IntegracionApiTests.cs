using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Shell.ViewModels;
using Agrosoft.Desktop.Modules.Territory.ViewModels;
using Agrosoft.Desktop.Modules.Users.ViewModels;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Users;

namespace Agrosoft.Desktop.Tests.Modules.Shell;

/// <summary>Comportamiento de la interfaz cuando los datos vienen de la API: carga, errores y origen de los datos.</summary>
public class IntegracionApiTests
{
    /// <summary>Servicio de usuarios que falla como lo haría la API (sin conexión, correo repetido…).</summary>
    private sealed class UsuariosQueFallan(ServicioDatosException? alCargar = null, ServicioDatosException? alCrear = null) : IUsuariosService
    {
        private readonly DemoUsuariosService _demo = new();

        public int Creados { get; private set; }

        public Task<IReadOnlyList<UsuarioRegistrado>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default) =>
            alCargar is null ? _demo.ObtenerUsuariosAsync(cancellationToken) : throw alCargar;

        public Task<UsuarioRegistrado> GuardarUsuarioAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
            _demo.GuardarUsuarioAsync(usuario, cancellationToken);

        public Task<UsuarioRegistrado> CrearUsuarioAsync(Usuario usuario, string contrasenaTemporal, CancellationToken cancellationToken = default)
        {
            if (alCrear is not null)
            {
                throw alCrear;
            }

            Creados++;
            return _demo.CrearUsuarioAsync(usuario, contrasenaTemporal, cancellationToken);
        }

        public Task<IReadOnlyList<KeyValuePair<string, string>>> ObtenerOpcionesProgramaAsync(CancellationToken cancellationToken = default) =>
            _demo.ObtenerOpcionesProgramaAsync(cancellationToken);

        public Task CambiarEstadoAsync(string usuarioId, EstadoUsuario estado, CancellationToken cancellationToken = default) =>
            _demo.CambiarEstadoAsync(usuarioId, estado, cancellationToken);

        public Task<IReadOnlyList<ProgramaFormacion>> ObtenerProgramasAsync(CancellationToken cancellationToken = default) =>
            _demo.ObtenerProgramasAsync(cancellationToken);

        public Task<ProgramaFormacion> GuardarProgramaAsync(ProgramaFormacion programa, CancellationToken cancellationToken = default) =>
            _demo.GuardarProgramaAsync(programa, cancellationToken);

        public Task EliminarProgramaAsync(string programaId, CancellationToken cancellationToken = default) =>
            _demo.EliminarProgramaAsync(programaId, cancellationToken);
    }

    [Fact]
    public async Task CargaFallida_MuestraElMotivoYPermiteReintentar()
    {
        var pagina = new UsuariosViewModel(
            new UsuariosQueFallan(alCargar: new ServicioDatosException(ErroresDatos.SinConexion)),
            Sesiones.Con(Rol.Administrador), new DialogService(), new Notificador());

        await pagina.EjecutarCargaAsync();

        Assert.Equal(ErroresDatos.SinConexion.Mensaje, pagina.ErrorCarga);
        Assert.False(pagina.EstaCargando);
        Assert.Empty(pagina.Filas);
    }

    [Fact]
    public async Task CargaCorrecta_NoDejaError()
    {
        var pagina = new UsuariosViewModel(new DemoUsuariosService(), Sesiones.Con(Rol.Administrador), new DialogService(), new Notificador());

        await pagina.EjecutarCargaAsync();

        Assert.Null(pagina.ErrorCarga);
        Assert.Equal(6, pagina.Filas.Count);
    }

    [Fact]
    public async Task CrearUsuarioRechazado_ElFormularioSigueAbiertoConElMotivo()
    {
        var servicio = new UsuariosQueFallan(alCrear: new ServicioDatosException(ErroresDatos.Invalido("Ya existe un usuario con ese correo")));
        var pagina = new UsuariosViewModel(servicio, Sesiones.Con(Rol.Administrador), new DialogService(), new Notificador());
        await pagina.EjecutarCargaAsync();
        pagina.CrearUsuarioCommand.Execute(null);
        var formulario = pagina.NuevoUsuario;
        (formulario.Nombre, formulario.Apellido, formulario.Correo, formulario.Identificacion, formulario.Contrasena) =
            ("Carlos", "Mendoza", "admin@agrosoft.co", "1", "Temporal2026");

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Ya existe un usuario con ese correo", formulario.Error);
        Assert.Equal(VistaUsuarios.CrearUsuario, pagina.Vista);
        Assert.Equal("Temporal2026", formulario.Contrasena);
    }

    [Fact]
    public async Task CrearUsuario_EnviaLaContrasenaTemporalYLuegoLaOlvida()
    {
        var servicio = new UsuariosQueFallan();
        var pagina = new UsuariosViewModel(servicio, Sesiones.Con(Rol.Administrador), new DialogService(), new Notificador());
        await pagina.EjecutarCargaAsync();
        pagina.CrearUsuarioCommand.Execute(null);
        var formulario = pagina.NuevoUsuario;
        (formulario.Nombre, formulario.Apellido, formulario.Correo, formulario.Identificacion, formulario.Contrasena) =
            ("Luisa", "Martínez", "luisa@agrosoft.co", "1", "Temporal2026");

        await formulario.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(1, servicio.Creados);
        Assert.Equal(string.Empty, formulario.Contrasena);
        Assert.Equal(VistaUsuarios.Lista, pagina.Vista);
    }

    [Fact]
    public void FormularioSinProgramasDisponibles_NoFalla()
    {
        var formulario = new UsuarioFormularioViewModel(null, [], (_, _) => Task.CompletedTask);

        Assert.Equal((string.Empty, string.Empty), (formulario.Programa, formulario.IdFicha));
    }

    [Fact]
    public void EtiquetaDeDemostracion_SoloEnModoApiYEnModulosSinConectar()
    {
        var api = new OrigenDatos(modoApi: true, [typeof(IUsuariosService), typeof(ITerritorioService)], [typeof(IUsuariosService)]);
        var simulado = new OrigenDatos(modoApi: false, [typeof(IUsuariosService), typeof(ITerritorioService)], []);

        Assert.False(ShellViewModel.UsaDatosSimulados(typeof(UsuariosViewModel), api));
        Assert.True(ShellViewModel.UsaDatosSimulados(typeof(UnidadesViewModel), api));

        // En modo simulado toda la aplicación es una demostración: no se marca pantalla por pantalla.
        Assert.False(ShellViewModel.UsaDatosSimulados(typeof(UnidadesViewModel), simulado));
        Assert.False(ShellViewModel.UsaDatosSimulados(null, api));
    }

    [Fact]
    public void EtiquetaDeDemostracion_NoCuentaLasDependenciasSoloDelModoSimulado()
    {
        // Inventario conectado; Finanzas todavía simulado pero solo se usa en modo simulado.
        Type[] datos = [typeof(Agrosoft.Core.Inventory.IInventarioService), typeof(Agrosoft.Core.Inventory.IReservasInventarioService),
            typeof(Agrosoft.Core.Inventory.IMovimientosInventarioService), typeof(Agrosoft.Core.Finance.IFinanzasService)];
        var api = new OrigenDatos(modoApi: true, datos, datos[..3]);

        Assert.False(ShellViewModel.UsaDatosSimulados(typeof(Agrosoft.Desktop.Modules.Inventory.ViewModels.InventarioViewModel), api));
        Assert.False(ShellViewModel.UsaDatosSimulados(typeof(Agrosoft.Desktop.Modules.Inventory.ViewModels.ItemFormularioViewModel), api));
        Assert.True(ShellViewModel.UsaDatosSimulados(typeof(Agrosoft.Desktop.Modules.Finance.ViewModels.FinanzasViewModel), api));
    }
}
