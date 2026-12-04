using System.ComponentModel;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Página con pantallas internas (por ejemplo el detalle de una actividad dentro de Actividades). El botón "Volver" de la
/// barra superior cierra primero la pantalla interna, igual que el evento agrosoft-internal-back del prototipo.
/// </summary>
public interface IVolverInterno : INotifyPropertyChanged
{
    /// <summary>True mientras hay una pantalla interna abierta.</summary>
    bool PuedeVolverInterno { get; }

    void VolverInterno();
}
