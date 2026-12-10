namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>
/// Captura las muestras biométricas (rostro, postura o voz) de una persona nueva con la cámara o el micrófono.
/// No guarda nada: devuelve los «embeddings» para que quien llama los guarde en <see cref="IPlantillasBiometricas"/>.
/// </summary>
public interface IEnrolamientoBiometrico
{
    /// <summary>Devuelve las muestras capturadas, o null si el usuario canceló o falló la captura.</summary>
    Task<float[][]?> CapturarAsync(ModoBiometrico modo, string? titulo = null);
}
