using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Shared.ViewModels;

/// <summary>
/// Confirmación de una acción ("¿Eliminar cosecha?", "Desactivar usuario"...), con el estilo del prototipo:
/// ícono, título, mensaje y botones Cancelar / Confirmar.
/// </summary>
public sealed partial class ConfirmacionViewModel(
    string titulo,
    string mensaje,
    string textoConfirmar = "Eliminar",
    bool esPeligro = true,
    string iconoKey = "TriangleAlert") : DialogoViewModel
{
    private readonly TaskCompletionSource<bool> _resultado = new();

    public string Titulo { get; } = titulo;

    public string Mensaje { get; } = mensaje;

    public string TextoConfirmar { get; } = textoConfirmar;

    public bool EsPeligro { get; } = esPeligro;

    public string IconoKey { get; } = iconoKey;

    public override double Ancho => 380;

    public Task<bool> Resultado => _resultado.Task;

    [RelayCommand]
    private void Confirmar()
    {
        _resultado.TrySetResult(true);
        Cerrar();
    }

    public override void AlCerrar() => _resultado.TrySetResult(false);
}
