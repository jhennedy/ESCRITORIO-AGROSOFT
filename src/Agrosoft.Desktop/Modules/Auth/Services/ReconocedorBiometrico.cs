using System.Windows;
using Agrosoft.Desktop.Modules.Auth.Views;

namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>
/// Abre <see cref="VentanaBiometria"/> como ventana modal sobre la ventana principal, para reconocer (ingreso) o para
/// capturar las muestras de una persona nueva (registro).
/// </summary>
public sealed class ReconocedorBiometrico(IPlantillasBiometricas? plantillas = null) : IReconocedorBiometrico, IEnrolamientoBiometrico
{
    public Task<string?> ReconocerAsync(ModoBiometrico modo)
    {
        var ventana = new VentanaBiometria(modo, plantillas?.ObtenerJson()) { Owner = Application.Current?.MainWindow };
        var reconocido = ventana.ShowDialog() == true ? ventana.UsuarioReconocido : null;
        return Task.FromResult(reconocido);
    }

    public Task<float[][]?> CapturarAsync(ModoBiometrico modo, string? titulo = null)
    {
        var ventana = new VentanaBiometria(modo, registro: true, titulo: titulo) { Owner = Application.Current?.MainWindow };
        var muestras = ventana.ShowDialog() == true ? ventana.MuestrasCapturadas : null;
        return Task.FromResult(muestras);
    }
}
