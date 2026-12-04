using Agrosoft.Core.Auth;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Users.ViewModels;

/// <summary>Sección de la página Usuarios.</summary>
public enum SeccionUsuarios
{
    Usuarios,
    Programas,
}

/// <summary>Vista activa dentro de la sección: la lista o el formulario de creación a página completa.</summary>
public enum VistaUsuarios
{
    Lista,
    CrearUsuario,
    CrearPrograma,
}

/// <summary>Fila de la tabla de usuarios.</summary>
public sealed record FilaUsuario(UsuarioRegistrado Registro)
{
    public Usuario Usuario => Registro.Usuario;

    public string Iniciales => Usuario.Iniciales;

    public string NombreCompleto => Usuario.NombreCompleto;

    public string Correo => Usuario.Correo;

    public string Identificacion => string.IsNullOrEmpty(Usuario.Identificacion) ? "—" : Usuario.Identificacion;

    /// <summary>ROL del prototipo: "Encargado Técnico" con mayúscula.</summary>
    public string Rol => UsuariosViewModel.TextoRol(Usuario.Rol);

    public string Programa => string.IsNullOrEmpty(Usuario.ProgramaFormacion) ? "Sin programa" : Usuario.ProgramaFormacion;

    public string Ficha => string.IsNullOrEmpty(Usuario.IdFicha) ? "Sin ficha" : $"Ficha {Usuario.IdFicha}";

    public string UltimoAcceso => Registro.UltimoAcceso;

    public bool Activo => Usuario.Estado == EstadoUsuario.Activo;

    public string Estado => Activo ? "Activo" : "Inactivo";

    public string AccionEstado => Activo ? "Desactivar" : "Activar";
}

/// <summary>Tarjeta de un programa de formación.</summary>
public sealed record TarjetaPrograma(ProgramaFormacion Programa)
{
    public string Nombre => Programa.Nombre;

    public string Detalle =>
        $"Ficha {Programa.NumeroFicha} · {Programa.Nivel} · {Programa.FechaInicio:yyyy-MM-dd} a {Programa.FechaFin:yyyy-MM-dd} · {Programa.Aprendices} aprendices";

    public Shared.Controls.EstiloInsignia Estado => Programa.EnEjecucion
        ? new("En ejecución", "#DCFCE7", "#15803D")
        : new("Finalizado", "#F1F5F9", "#64748B");
}

/// <summary>
/// Usuarios (Usuarios.tsx + TabProgramas de Formacion.tsx): sección Usuarios con búsqueda, filtros por rol y estado,
/// tabla, "Crear Usuario" a página completa, edición en modal y activar / desactivar; sección Programas con búsqueda,
/// filtros, "Nuevo Programa" a página completa, edición en modal y eliminación. Solo para el administrador.
/// </summary>
public sealed partial class UsuariosViewModel : PageViewModel
{
    public const string Todos = "todos";

    private readonly IUsuariosService _servicio;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private IReadOnlyList<UsuarioRegistrado> _usuarios = [];
    private IReadOnlyList<ProgramaFormacion> _programas = [];

    /// <summary>Programas asignables en el formulario de usuario (nombre → ficha): del prototipo o de la API.</summary>
    private IReadOnlyList<KeyValuePair<string, string>> _opcionesPrograma = [];

    public UsuariosViewModel(IUsuariosService servicio, ISessionService sesion, IDialogService dialogos, INotificador notificador)
        : base(PageCatalog.Obtener(PageKey.Usuarios))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _servicio = servicio;
        _dialogos = dialogos;
        _notificador = notificador;
        EsAdministrador = sesion.SesionActual?.Usuario.Rol == Core.Users.Rol.Administrador;
        NuevoUsuario = CrearFormularioUsuario();
        NuevoPrograma = CrearFormularioPrograma(null);
    }

    public bool EsAdministrador { get; }

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesRol { get; } =
    [
        new(Todos, "Todos los roles"),
        new(nameof(Core.Users.Rol.Administrador), "Administrador"),
        new(nameof(Core.Users.Rol.Aprendiz), "Aprendiz"),
        new(nameof(Core.Users.Rol.Tecnico), "Encargado Técnico"),
    ];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesEstado { get; } =
        [new(Todos, "Todos"), new("activo", "Activo"), new("inactivo", "Inactivo")];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesNivel { get; } =
        [new(Todos, "Todos"), .. NivelesFormacion.Todos.Select(n => new KeyValuePair<string, string>(n, n))];

    public IReadOnlyList<KeyValuePair<string, string>> OpcionesEstadoPrograma { get; } =
        [new(Todos, "Todos"), new("en_ejecucion", "En ejecución"), new("finalizado", "Finalizados")];

    [ObservableProperty]
    public partial SeccionUsuarios Seccion { get; set; }

    [ObservableProperty]
    public partial VistaUsuarios Vista { get; private set; }

    // ── Usuarios ──
    [ObservableProperty]
    public partial string Busqueda { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FiltroRol { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstado { get; set; } = Todos;

    [ObservableProperty]
    public partial IReadOnlyList<FilaUsuario> Filas { get; private set; } = [];

    [ObservableProperty]
    public partial UsuarioFormularioViewModel NuevoUsuario { get; private set; }

    // ── Programas ──
    [ObservableProperty]
    public partial string BusquedaPrograma { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FiltroNivel { get; set; } = Todos;

    [ObservableProperty]
    public partial string FiltroEstadoPrograma { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinProgramas))]
    public partial IReadOnlyList<TarjetaPrograma> Programas { get; private set; } = [];

    public bool SinProgramas => Programas.Count == 0;

    [ObservableProperty]
    public partial ProgramaFormularioViewModel NuevoPrograma { get; private set; }

    partial void OnBusquedaChanged(string value) => FiltrarUsuarios();

    partial void OnFiltroRolChanged(string value) => FiltrarUsuarios();

    partial void OnFiltroEstadoChanged(string value) => FiltrarUsuarios();

    partial void OnBusquedaProgramaChanged(string value) => FiltrarProgramas();

    partial void OnFiltroNivelChanged(string value) => FiltrarProgramas();

    partial void OnFiltroEstadoProgramaChanged(string value) => FiltrarProgramas();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (!EsAdministrador)
        {
            return;
        }

        _usuarios = await _servicio.ObtenerUsuariosAsync(cancellationToken);
        _programas = await _servicio.ObtenerProgramasAsync(cancellationToken);
        _opcionesPrograma = await _servicio.ObtenerOpcionesProgramaAsync(cancellationToken);
        NuevoUsuario = CrearFormularioUsuario();
        FiltrarUsuarios();
        FiltrarProgramas();
    }

    public static string TextoRol(Rol rol) => rol switch
    {
        Core.Users.Rol.Administrador => "Administrador",
        Core.Users.Rol.Tecnico => "Encargado Técnico",
        _ => "Aprendiz",
    };

    [RelayCommand]
    private void CrearUsuario()
    {
        NuevoUsuario = CrearFormularioUsuario();
        Vista = VistaUsuarios.CrearUsuario;
    }

    [RelayCommand]
    private void CrearPrograma()
    {
        NuevoPrograma = CrearFormularioPrograma(null);
        Vista = VistaUsuarios.CrearPrograma;
    }

    [RelayCommand]
    private void VolverALista() => Vista = VistaUsuarios.Lista;

    [RelayCommand]
    private void EditarUsuario(FilaUsuario? fila)
    {
        if (EsAdministrador && fila is not null)
        {
            _dialogos.Abrir(new UsuarioFormularioViewModel(fila.Usuario, _opcionesPrograma, GuardarUsuarioAsync));
        }
    }

    [RelayCommand]
    private async Task CambiarEstadoAsync(FilaUsuario? fila)
    {
        if (fila is null)
        {
            return;
        }

        var accion = fila.Activo ? "desactivar" : "activar";
        var confirmado = await _dialogos.ConfirmarAsync(
            $"{fila.AccionEstado} usuario", $"¿Estás seguro de que deseas {accion} a {fila.NombreCompleto}?", "Confirmar",
            esPeligro: fila.Activo, iconoKey: fila.Activo ? "CircleX" : "CircleCheck");
        if (!confirmado)
        {
            return;
        }

        await _servicio.CambiarEstadoAsync(fila.Usuario.Id, fila.Activo ? EstadoUsuario.Inactivo : EstadoUsuario.Activo);
        _usuarios = await _servicio.ObtenerUsuariosAsync();
        FiltrarUsuarios();
        _notificador.Mostrar($"Usuario {(fila.Activo ? "desactivado" : "activado")} correctamente");
    }

    [RelayCommand]
    private void EditarPrograma(TarjetaPrograma? tarjeta)
    {
        if (EsAdministrador && tarjeta is not null)
        {
            _dialogos.Abrir(CrearFormularioPrograma(tarjeta.Programa));
        }
    }

    [RelayCommand]
    private async Task EliminarProgramaAsync(TarjetaPrograma? tarjeta)
    {
        if (!EsAdministrador || tarjeta is null
            || !await _dialogos.ConfirmarAsync("¿Eliminar?", "¿Eliminar este programa de formación?", iconoKey: "Trash2"))
        {
            return;
        }

        await _servicio.EliminarProgramaAsync(tarjeta.Programa.Id);
        await RecargarProgramasAsync();
        _notificador.Mostrar("Programa eliminado");
    }

    private UsuarioFormularioViewModel CrearFormularioUsuario() => new(null, _opcionesPrograma, GuardarUsuarioAsync);

    private ProgramaFormularioViewModel CrearFormularioPrograma(ProgramaFormacion? programa) => new(programa, GuardarProgramaAsync);

    /// <summary>Crea (con su contraseña temporal) o actualiza el usuario y vuelve a leer la lista guardada.</summary>
    private async Task GuardarUsuarioAsync(Usuario usuario, string contrasenaTemporal)
    {
        var esNuevo = string.IsNullOrEmpty(usuario.Id);
        if (esNuevo)
        {
            await _servicio.CrearUsuarioAsync(usuario, contrasenaTemporal);
        }
        else
        {
            await _servicio.GuardarUsuarioAsync(usuario);
        }

        _usuarios = await _servicio.ObtenerUsuariosAsync();
        FiltrarUsuarios();
        Vista = VistaUsuarios.Lista;
        _notificador.Mostrar(esNuevo ? "Usuario creado y activado correctamente" : "Usuario actualizado correctamente");
    }

    private async Task GuardarProgramaAsync(ProgramaFormacion programa)
    {
        var esNuevo = string.IsNullOrEmpty(programa.Id);
        await _servicio.GuardarProgramaAsync(programa);
        await RecargarProgramasAsync();
        Vista = VistaUsuarios.Lista;
        _notificador.Mostrar(esNuevo ? "Programa registrado" : "Programa actualizado");
    }

    /// <summary>Los programas también alimentan las opciones del formulario de usuario.</summary>
    private async Task RecargarProgramasAsync()
    {
        _programas = await _servicio.ObtenerProgramasAsync();
        _opcionesPrograma = await _servicio.ObtenerOpcionesProgramaAsync();
        FiltrarProgramas();
    }

    private void FiltrarUsuarios()
    {
        var consulta = Busqueda.Trim();
        Filas = _usuarios.Where(r =>
                $"{r.Usuario.Nombre} {r.Usuario.Apellido} {r.Usuario.Correo}".Contains(consulta, StringComparison.CurrentCultureIgnoreCase)
                && (FiltroRol == Todos || r.Usuario.Rol.ToString() == FiltroRol)
                && (FiltroEstado == Todos || (FiltroEstado == "activo") == (r.Usuario.Estado == EstadoUsuario.Activo)))
            .Select(r => new FilaUsuario(r)).ToList();
    }

    private void FiltrarProgramas()
    {
        var consulta = BusquedaPrograma.Trim();
        Programas = _programas.Where(p =>
                (p.Nombre.Contains(consulta, StringComparison.CurrentCultureIgnoreCase) || p.NumeroFicha.Contains(consulta, StringComparison.Ordinal))
                && (FiltroNivel == Todos || p.Nivel == FiltroNivel)
                && (FiltroEstadoPrograma == Todos || (FiltroEstadoPrograma == "en_ejecucion") == p.EnEjecucion))
            .Select(p => new TarjetaPrograma(p)).ToList();
    }
}
