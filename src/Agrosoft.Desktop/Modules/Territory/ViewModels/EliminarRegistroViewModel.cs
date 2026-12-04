using Agrosoft.Core.Common;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>Tipos de registro que se eliminan desde el detalle de unidad (DeleteTarget.type).</summary>
public enum TipoRegistroTerritorio
{
    Unidad,
    Lote,
    Sublote,
    Cultivo,
}

/// <summary>
/// "Eliminar unidad productiva / lote / sublote / cultivo" (DeleteConfirmationModal de DetalleUnidad.tsx).
/// Si el registro tiene dependencias, el diálogo sigue abierto y muestra el motivo.
/// </summary>
public sealed partial class EliminarRegistroViewModel : DialogoViewModel
{
    private readonly Func<Task<Result<bool>>> _eliminar;
    private readonly Action _alEliminar;

    public EliminarRegistroViewModel(TipoRegistroTerritorio tipo, string nombre, Func<Task<Result<bool>>> eliminar, Action alEliminar)
    {
        Tipo = tipo;
        Nombre = nombre;
        _eliminar = eliminar;
        _alEliminar = alEliminar;
    }

    public override double Ancho => 400;

    public TipoRegistroTerritorio Tipo { get; }

    public string Nombre { get; }

    public string Titulo => Tipo switch
    {
        TipoRegistroTerritorio.Unidad => "Eliminar unidad productiva",
        TipoRegistroTerritorio.Lote => "Eliminar lote",
        TipoRegistroTerritorio.Sublote => "Eliminar sublote",
        _ => "Eliminar cultivo",
    };

    public string Nota => Tipo switch
    {
        TipoRegistroTerritorio.Unidad => "Solo se puede eliminar si no tiene lotes. También se borran sus metas de producción.",
        TipoRegistroTerritorio.Lote => "Solo se puede eliminar si no tiene sublotes, cultivos ni sensores.",
        TipoRegistroTerritorio.Sublote => "Solo se puede eliminar si no tiene cultivos ni sensores.",
        _ => "Solo se puede eliminar si no tiene actividades, cosechas, ventas ni registros fitosanitarios.",
    };

    /// <summary>Motivo por el que no se pudo eliminar (dependencias), o null.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEliminar))]
    [NotifyCanExecuteChangedFor(nameof(EliminarCommand), nameof(CancelarCommand))]
    public partial bool Eliminando { get; private set; }

    public string TextoEliminar => Eliminando ? "Eliminando..." : "Eliminar";

    private bool Libre() => !Eliminando;

    [RelayCommand(CanExecute = nameof(Libre))]
    private async Task EliminarAsync()
    {
        Eliminando = true;
        Error = null;
        try
        {
            var resultado = await _eliminar();
            if (!resultado.EsExitoso)
            {
                Error = resultado.Error?.Mensaje;
                return;
            }

            Cerrar();
            _alEliminar();
        }
        finally
        {
            Eliminando = false;
        }
    }

    [RelayCommand(CanExecute = nameof(Libre))]
    private void Cancelar() => Cerrar();
}
