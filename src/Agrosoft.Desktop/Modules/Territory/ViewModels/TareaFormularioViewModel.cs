using System.Globalization;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Modal "Nueva Tarea" / "Editar Tarea" (Calendario.tsx, 520 px). Título, fecha y hora son obligatorios;
/// la tarea nueva empieza con unidad "Todas", responsable "Andrés Torres", hora 08:00, prioridad media y estado pendiente.
/// </summary>
public sealed partial class TareaFormularioViewModel : DialogoViewModel
{
    private readonly Tarea? _original;
    private readonly Func<Tarea, Task> _alGuardar;

    public TareaFormularioViewModel(
        IReadOnlyList<string> unidades,
        IReadOnlyList<string> responsables,
        Tarea? original,
        DateOnly hoy,
        Func<Tarea, Task> alGuardar)
    {
        ArgumentNullException.ThrowIfNull(unidades);
        ArgumentNullException.ThrowIfNull(responsables);
        Unidades = unidades;
        Responsables = responsables;
        _original = original;
        _alGuardar = alGuardar;
        Titulo = original?.Titulo ?? string.Empty;
        Descripcion = original?.Descripcion ?? string.Empty;
        Unidad = original?.Unidad ?? unidades.FirstOrDefault() ?? string.Empty;
        Responsable = original?.Responsable ?? responsables.FirstOrDefault() ?? string.Empty;
        Fecha = (original?.Fecha ?? hoy).ToDateTime(TimeOnly.MinValue);
        Hora = (original?.Hora ?? new TimeOnly(8, 0)).ToString("HH:mm", CultureInfo.InvariantCulture);
        Prioridad = original?.Prioridad ?? PrioridadTareaCalendario.Media;
        Estado = original?.Estado ?? EstadoTarea.Pendiente;
    }

    public override double Ancho => 520;

    public bool EsNueva => _original is null;

    public string TituloModal => EsNueva ? "Nueva Tarea" : "Editar Tarea";

    public string TextoGuardar => EsNueva ? "Crear tarea" : "Guardar cambios";

    public IReadOnlyList<string> Unidades { get; }

    public IReadOnlyList<string> Responsables { get; }

    public IReadOnlyList<KeyValuePair<PrioridadTareaCalendario, string>> Prioridades { get; } =
        Enum.GetValues<PrioridadTareaCalendario>().Select(p => KeyValuePair.Create(p, EstilosTarea.Prioridad(p).Texto)).ToList();

    public IReadOnlyList<KeyValuePair<EstadoTarea, string>> Estados { get; } =
        Enum.GetValues<EstadoTarea>().Select(e => KeyValuePair.Create(e, EstilosTarea.Estado(e).Texto)).ToList();

    [ObservableProperty]
    public partial string Titulo { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [ObservableProperty]
    public partial string Unidad { get; set; }

    [ObservableProperty]
    public partial string Responsable { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; }

    /// <summary>Hora en formato 24 h "HH:mm" (input type="time").</summary>
    [ObservableProperty]
    public partial string Hora { get; set; }

    [ObservableProperty]
    public partial PrioridadTareaCalendario Prioridad { get; set; }

    [ObservableProperty]
    public partial EstadoTarea Estado { get; set; }

    [ObservableProperty]
    public partial string? ErrorTitulo { get; private set; }

    [ObservableProperty]
    public partial string? ErrorFecha { get; private set; }

    [ObservableProperty]
    public partial string? ErrorHora { get; private set; }

    partial void OnTituloChanged(string value) => ErrorTitulo = null;

    partial void OnFechaChanged(DateTime? value) => ErrorFecha = null;

    partial void OnHoraChanged(string value) => ErrorHora = null;

    public bool Validar()
    {
        ErrorTitulo = string.IsNullOrWhiteSpace(Titulo) ? "Ingresa el título de la tarea." : null;
        ErrorFecha = Fecha is null ? "Selecciona la fecha." : null;
        ErrorHora = LeerHora(Hora) is null ? "Ingresa la hora en formato 24 h, por ejemplo 08:00." : null;
        return ErrorTitulo is null && ErrorFecha is null && ErrorHora is null;
    }

    public Tarea CrearTarea() => new(
        _original?.Id ?? string.Empty,
        Titulo.Trim(),
        Descripcion.Trim(),
        Unidad,
        Responsable,
        DateOnly.FromDateTime(Fecha!.Value),
        LeerHora(Hora)!.Value,
        Prioridad,
        Estado);

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (!Validar())
        {
            return;
        }

        Cerrar();
        await _alGuardar(CrearTarea());
    }

    public static TimeOnly? LeerHora(string? texto) =>
        TimeOnly.TryParseExact(texto?.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
            ? hora
            : null;
}
