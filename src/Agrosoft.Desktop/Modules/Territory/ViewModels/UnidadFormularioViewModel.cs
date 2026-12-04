using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Formulario de unidad productiva: "Nueva unidad productiva" (UnidadesProductivas.tsx) y
/// "Editar unidad" (UnitEditScreen de DetalleUnidad.tsx). Mismos campos y validaciones.
/// </summary>
public sealed partial class UnidadFormularioViewModel : ViewModelBase
{
    private readonly UnidadProductiva? _original;
    private readonly Func<UnidadProductiva, Task> _alGuardar;
    private readonly Action _alCancelar;

    public UnidadFormularioViewModel(
        IReadOnlyList<PersonaResponsable> responsables,
        UnidadProductiva? original,
        Func<UnidadProductiva, Task> alGuardar,
        Action alCancelar)
    {
        Responsables = responsables;
        _original = original;
        _alGuardar = alGuardar;
        _alCancelar = alCancelar;
        Nombre = original?.Nombre ?? string.Empty;
        ResponsableId = original?.ResponsableId;
        Descripcion = original?.Descripcion ?? string.Empty;
        Estado = original?.Estado == EstadoUnidad.Inactiva ? EstadoUnidad.Inactiva : EstadoUnidad.Activa;
    }

    public bool EsNueva => _original is null;

    /// <summary>"Nueva unidad productiva" o "Editar unidad".</summary>
    public string Titulo => EsNueva ? "Nueva unidad productiva" : "Editar unidad";

    public string Subtitulo => EsNueva
        ? "Registra la unidad principal que agrupará lotes, sublotes y cultivos."
        : $"Unidad productiva: {_original!.Nombre}";

    public string TextoGuardar => EsNueva ? "Guardar unidad productiva" : "Guardar cambios";

    public IReadOnlyList<PersonaResponsable> Responsables { get; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string? ResponsableId { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    /// <summary>Activa o Inactiva (control segmentado "Activo / Inactivo").</summary>
    [ObservableProperty]
    public partial EstadoUnidad Estado { get; set; }

    [ObservableProperty]
    public partial string? ErrorNombre { get; private set; }

    [ObservableProperty]
    public partial string? ErrorResponsable { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial bool Guardando { get; private set; }

    partial void OnNombreChanged(string value) => ErrorNombre = null;

    partial void OnResponsableIdChanged(string? value) => ErrorResponsable = null;

    /// <summary>Valida los campos obligatorios y devuelve true si se puede guardar.</summary>
    public bool Validar()
    {
        ErrorNombre = string.IsNullOrWhiteSpace(Nombre) ? "Ingresa el nombre de la unidad productiva." : null;
        ErrorResponsable = Responsables.Any(r => r.Id == ResponsableId) ? null : "Selecciona el responsable de la unidad.";
        return ErrorNombre is null && ErrorResponsable is null;
    }

    /// <summary>Construye la unidad con los datos del formulario.</summary>
    public UnidadProductiva CrearUnidad(DateOnly hoy)
    {
        var responsable = Responsables.First(r => r.Id == ResponsableId);
        var basica = _original ?? new UnidadProductiva(string.Empty, string.Empty, string.Empty, null, string.Empty,
            EstadoUnidad.Activa, hoy, 0, 0, 0, 0);
        return basica with
        {
            Nombre = Nombre.Trim(),
            Descripcion = Descripcion.Trim(),
            ResponsableId = responsable.Id,
            Responsable = responsable.NombreCompleto,
            Estado = Estado,
        };
    }

    private bool PuedeGuardar() => !Guardando;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        if (!Validar())
        {
            return;
        }

        Guardando = true;
        try
        {
            await _alGuardar(CrearUnidad(DateOnly.FromDateTime(DateTime.Today)));
        }
        finally
        {
            Guardando = false;
        }
    }

    [RelayCommand]
    private void Cancelar() => _alCancelar();
}
