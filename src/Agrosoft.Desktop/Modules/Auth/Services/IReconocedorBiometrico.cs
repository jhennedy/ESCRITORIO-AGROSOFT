namespace Agrosoft.Desktop.Modules.Auth.Services;

/// <summary>Formas de reconocimiento biométrico disponibles (un modelo de Teachable Machine por cada una).</summary>
public enum ModoBiometrico
{
    Rostro,
    Voz,
    Postura,
}

/// <summary>
/// Reconoce a una persona con la cámara o el micrófono. Solo identifica (devuelve la clase del modelo, p. ej.
/// «Maicol Laverde»): no inicia sesión ni da acceso por sí mismo.
/// </summary>
public interface IReconocedorBiometrico
{
    /// <summary>Devuelve el nombre reconocido, o null si el usuario canceló la ventana.</summary>
    Task<string?> ReconocerAsync(ModoBiometrico modo);
}
