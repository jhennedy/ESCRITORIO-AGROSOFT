namespace Agrosoft.Core.Users;

/// <summary>
/// Roles del sistema definidos en el prototipo de Figma Make.
/// En la API se representan como "admin", "productor" y "aprendiz".
/// </summary>
public enum Rol
{
    /// <summary>Administrador del sistema ("admin").</summary>
    Administrador,

    /// <summary>Encargado técnico ("productor" en la API y en el prototipo).</summary>
    Tecnico,

    /// <summary>Aprendiz SENA ("aprendiz").</summary>
    Aprendiz,
}
