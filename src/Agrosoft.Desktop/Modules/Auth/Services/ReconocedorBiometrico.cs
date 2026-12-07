using System.Windows;
using Agrosoft.Desktop.Modules.Auth.Views;

namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>Abre <see cref="VentanaBiometria"/> como ventana modal sobre la ventana principal.</summary>
public sealed class ReconocedorBiometrico : IReconocedorBiometrico
{
    public Task<string?> ReconocerAsync(ModoBiometrico modo)
    {
        var ventana = new VentanaBiometria(modo) { Owner = Application.Current?.MainWindow };
        var reconocido = ventana.ShowDialog() == true ? ventana.UsuarioReconocido : null;
        return Task.FromResult(reconocido);
    }
}
