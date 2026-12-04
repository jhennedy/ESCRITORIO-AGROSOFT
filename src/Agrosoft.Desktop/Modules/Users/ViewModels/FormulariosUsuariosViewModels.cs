using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Users.ViewModels;

/// <summary>
/// Datos de un usuario: página "Crear Usuario" (nombre, apellido, correo e identificación obligatorios, teléfono,
/// contraseña temporal, rol, programa e ID de ficha) y modal "Editar Usuario" (540 px, con estado).
/// </summary>
public sealed partial class UsuarioFormularioViewModel : DialogoViewModel
{
    private readonly Usuario? _original;
    private readonly Func<Usuario, string, Task> _alGuardar;

    /// <param name="alGuardar">Recibe el usuario y la contraseña temporal (vacía al editar).</param>
    public UsuarioFormularioViewModel(Usuario? original, IReadOnlyList<KeyValuePair<string, string>> programas, Func<Usuario, string, Task> alGuardar)
    {
        _original = original;
        _alGuardar = alGuardar;
        Programas = programas;
        Nombre = original?.Nombre ?? string.Empty;
        Apellido = original?.Apellido ?? string.Empty;
        Correo = original?.Correo ?? string.Empty;
        Identificacion = original?.Identificacion ?? string.Empty;
        Telefono = original?.Telefono ?? string.Empty;
        Rol = original?.Rol ?? Core.Users.Rol.Aprendiz;
        Estado = original?.Estado ?? EstadoUsuario.Activo;
        // Sin opciones (la API aún no tiene programas): el administrador puede escribir la ficha a mano.
        Programa = original?.ProgramaFormacion ?? (programas.Count > 0 ? programas[0].Key : string.Empty);
        IdFicha = original?.IdFicha ?? (programas.Count > 0 ? programas[0].Value : string.Empty);
    }

    public override double Ancho => 540;

    public bool EsNuevo => _original is null;

    public IReadOnlyList<KeyValuePair<string, string>> Programas { get; }

    public IReadOnlyList<KeyValuePair<Rol, string>> Roles { get; } =
    [
        new(Core.Users.Rol.Administrador, "Administrador"),
        new(Core.Users.Rol.Aprendiz, "Aprendiz"),
        new(Core.Users.Rol.Tecnico, "Encargado Técnico"),
    ];

    public IReadOnlyList<KeyValuePair<EstadoUsuario, string>> Estados { get; } =
        [new(EstadoUsuario.Activo, "Activo"), new(EstadoUsuario.Inactivo, "Inactivo")];

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Apellido { get; set; }

    [ObservableProperty]
    public partial string Correo { get; set; }

    [ObservableProperty]
    public partial string Identificacion { get; set; }

    [ObservableProperty]
    public partial string Telefono { get; set; }

    [ObservableProperty]
    public partial string Contrasena { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Rol Rol { get; set; }

    [ObservableProperty]
    public partial EstadoUsuario Estado { get; set; }

    [ObservableProperty]
    public partial string Programa { get; set; }

    [ObservableProperty]
    public partial string IdFicha { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Al elegir un programa se completa su ficha.</summary>
    partial void OnProgramaChanged(string value)
    {
        var programa = Programas.FirstOrDefault(p => p.Key == value);
        if (programa.Key is not null && !string.IsNullOrEmpty(programa.Value))
        {
            IdFicha = programa.Value;
        }
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (EsNuevo && (string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(Apellido)
            || string.IsNullOrWhiteSpace(Correo) || string.IsNullOrWhiteSpace(Identificacion)))
        {
            Error = "Completa los campos obligatorios (*).";
            return;
        }

        Error = null;
        var usuario = (_original ?? new Usuario(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, Rol, EstadoUsuario.Activo)) with
        {
            Nombre = Nombre.Trim(),
            Apellido = Apellido.Trim(),
            Correo = Correo.Trim(),
            Identificacion = Identificacion.Trim(),
            Telefono = Telefono.Trim(),
            Rol = Rol,
            Estado = EsNuevo ? EstadoUsuario.Activo : Estado,
            ProgramaFormacion = EsNuevo ? Programa : _original!.ProgramaFormacion,
            IdFicha = EsNuevo ? IdFicha : _original!.IdFicha,
        };
        try
        {
            await _alGuardar(usuario, EsNuevo ? Contrasena : string.Empty);
        }
        catch (ServicioDatosException ex)
        {
            // El formulario sigue abierto con lo escrito y el motivo (validación, correo repetido, sin permiso…).
            Error = ex.Message;
            return;
        }

        // La contraseña no se conserva en memoria más de lo necesario.
        Contrasena = string.Empty;
        Cerrar();
    }
}

/// <summary>
/// Datos de un programa de formación: página "Nuevo Programa" y modal "Editar Programa" (540 px).
/// Número de ficha, nombre, fechas y cantidad de aprendices son obligatorios.
/// </summary>
public sealed partial class ProgramaFormularioViewModel : DialogoViewModel
{
    private readonly ProgramaFormacion? _original;
    private readonly Func<ProgramaFormacion, Task> _alGuardar;

    public ProgramaFormularioViewModel(ProgramaFormacion? original, Func<ProgramaFormacion, Task> alGuardar)
    {
        _original = original;
        _alGuardar = alGuardar;
        NumeroFicha = original?.NumeroFicha ?? string.Empty;
        Nombre = original?.Nombre ?? string.Empty;
        Nivel = original?.Nivel ?? "Técnico";
        EnEjecucion = original?.EnEjecucion ?? true;
        FechaInicio = original?.FechaInicio.ToDateTime(TimeOnly.MinValue);
        FechaFin = original?.FechaFin.ToDateTime(TimeOnly.MinValue);
        Aprendices = (original?.Aprendices ?? 0).ToString(CultureInfo.InvariantCulture);
    }

    public override double Ancho => 540;

    public bool EsNuevo => _original is null;

    public string TituloModal => EsNuevo ? "Nuevo Programa" : "Editar Programa";

    public string TextoGuardar => EsNuevo ? "Registrar programa" : "Guardar cambios";

    public IReadOnlyList<string> Niveles { get; } = NivelesFormacion.Todos;

    public IReadOnlyList<KeyValuePair<bool, string>> Estados { get; } = [new(true, "En ejecución"), new(false, "Finalizado")];

    [ObservableProperty]
    public partial string NumeroFicha { get; set; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Nivel { get; set; }

    [ObservableProperty]
    public partial bool EnEjecucion { get; set; }

    [ObservableProperty]
    public partial DateTime? FechaInicio { get; set; }

    [ObservableProperty]
    public partial DateTime? FechaFin { get; set; }

    [ObservableProperty]
    public partial string Aprendices { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var aprendices = int.TryParse(Aprendices, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cantidad) ? Math.Max(0, cantidad) : -1;
        if (string.IsNullOrWhiteSpace(NumeroFicha) || string.IsNullOrWhiteSpace(Nombre) || FechaInicio is null || FechaFin is null || aprendices < 0)
        {
            Error = "Completa los campos obligatorios (*).";
            return;
        }

        Error = null;
        var programa = new ProgramaFormacion(
            _original?.Id ?? string.Empty, Nombre.Trim(), NumeroFicha.Trim(), Nivel, EnEjecucion,
            DateOnly.FromDateTime(FechaInicio.Value), DateOnly.FromDateTime(FechaFin.Value), aprendices);
        try
        {
            await _alGuardar(programa);
        }
        catch (ServicioDatosException ex)
        {
            Error = ex.Message;
            return;
        }

        Cerrar();
    }
}
