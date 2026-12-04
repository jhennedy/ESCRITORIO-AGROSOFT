using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Modal de detalle de una tarea (viewTarea de Calendario.tsx, 460 px): ícono del estado, título, prioridad y estado,
/// descripción, 4 datos y botones Cerrar / Editar / Eliminar según el rol.
/// </summary>
public sealed partial class DetalleTareaViewModel : DialogoViewModel
{
    private readonly Action<Tarea> _editar;
    private readonly Func<Tarea, Task<bool>> _eliminar;

    public DetalleTareaViewModel(Tarea tarea, bool puedeEditar, bool puedeEliminar, Action<Tarea> editar, Func<Tarea, Task<bool>> eliminar)
    {
        ArgumentNullException.ThrowIfNull(tarea);
        Fila = new FilaTarea(tarea);
        PuedeEditar = puedeEditar;
        PuedeEliminar = puedeEliminar;
        _editar = editar;
        _eliminar = eliminar;
    }

    public override double Ancho => 460;

    public FilaTarea Fila { get; }

    public Tarea Tarea => Fila.Tarea;

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public string TextoPrioridad => $"Prioridad: {Fila.Prioridad.Texto}";

    public string Fecha => FormatoCo.FechaIso(Tarea.Fecha);

    public string Hora => FormatoCo.Hora(Tarea.Hora);

    /// <summary>"Editar" cierra el detalle y abre el formulario (openEdit del prototipo).</summary>
    [RelayCommand]
    private void Editar()
    {
        if (!PuedeEditar)
        {
            return;
        }

        Cerrar();
        _editar(Tarea);
    }

    /// <summary>"Eliminar" pide confirmación encima del detalle; si se confirma, se cierran ambos.</summary>
    [RelayCommand]
    private async Task EliminarAsync()
    {
        if (PuedeEliminar && await _eliminar(Tarea))
        {
            Cerrar();
        }
    }
}
