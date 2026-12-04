using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>
/// Pila de diálogos: una confirmación abierta desde un formulario modal vuelve al formulario al cerrarse.
/// </summary>
public sealed partial class DialogService : ObservableObject, IDialogService
{
    private readonly Stack<DialogoViewModel> _abiertos = new();

    [ObservableProperty]
    public partial DialogoViewModel? Actual { get; private set; }

    public void Abrir(DialogoViewModel dialogo)
    {
        ArgumentNullException.ThrowIfNull(dialogo);
        dialogo.CierreSolicitado += AlSolicitarCierre;
        _abiertos.Push(dialogo);
        Actual = dialogo;
    }

    public void Cerrar()
    {
        if (Actual is { } actual)
        {
            Quitar(actual);
        }
    }

    public Task<bool> ConfirmarAsync(string titulo, string mensaje, string textoConfirmar = "Eliminar", bool esPeligro = true, string iconoKey = "TriangleAlert")
    {
        var confirmacion = new ConfirmacionViewModel(titulo, mensaje, textoConfirmar, esPeligro, iconoKey);
        Abrir(confirmacion);
        return confirmacion.Resultado;
    }

    private void AlSolicitarCierre(object? sender, EventArgs e)
    {
        if (sender is DialogoViewModel dialogo)
        {
            Quitar(dialogo);
        }
    }

    private void Quitar(DialogoViewModel dialogo)
    {
        dialogo.CierreSolicitado -= AlSolicitarCierre;
        var restantes = _abiertos.Where(d => d != dialogo).Reverse().ToList();
        _abiertos.Clear();
        foreach (var d in restantes)
        {
            _abiertos.Push(d);
        }

        dialogo.AlCerrar();
        Actual = _abiertos.Count > 0 ? _abiertos.Peek() : null;
    }
}
