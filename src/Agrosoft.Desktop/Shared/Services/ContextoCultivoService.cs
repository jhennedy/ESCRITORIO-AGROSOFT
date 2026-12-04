using System.ComponentModel;
using Agrosoft.Core.Territory;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>
/// Cultivo activo de la sesión (selectedCultivoId / cropContext de App.tsx).
/// Con un cultivo activo el menú lateral cambia al modo cultivo y los módulos de campo muestran solo sus registros.
/// </summary>
public interface IContextoCultivo : INotifyPropertyChanged
{
    ContextoCultivo? Actual { get; }

    bool HayCultivoActivo { get; }

    /// <summary>Se dispara al seleccionar o quitar el cultivo activo.</summary>
    event EventHandler? Cambiado;

    /// <summary>Activa un cultivo resolviendo su unidad, lote y sublote. Devuelve false si ya no existe.</summary>
    Task<bool> SeleccionarAsync(string cultivoId, CancellationToken cancellationToken = default);

    /// <summary>Vuelve al modo general (clearCultivo del prototipo).</summary>
    void Limpiar();
}

/// <summary>El contexto dura solo mientras la sesión está abierta, como en el prototipo.</summary>
public sealed partial class ContextoCultivoService(ITerritorioService territorio) : ObservableObject, IContextoCultivo
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayCultivoActivo))]
    public partial ContextoCultivo? Actual { get; private set; }

    public bool HayCultivoActivo => Actual is not null;

    public event EventHandler? Cambiado;

    public async Task<bool> SeleccionarAsync(string cultivoId, CancellationToken cancellationToken = default)
    {
        var contexto = await territorio.ObtenerContextoCultivoAsync(cultivoId, cancellationToken);
        if (contexto is null)
        {
            return false;
        }

        Actual = contexto;
        Cambiado?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Limpiar()
    {
        if (Actual is null)
        {
            return;
        }

        Actual = null;
        Cambiado?.Invoke(this, EventArgs.Empty);
    }
}
