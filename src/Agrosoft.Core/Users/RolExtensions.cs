namespace Agrosoft.Core.Users;

/// <summary>Textos de presentación de los roles, iguales a los del prototipo.</summary>
public static class RolExtensions
{
    public static string ANombreVisible(this Rol rol) => rol switch
    {
        Rol.Administrador => "Administrador",
        Rol.Tecnico => "Encargado técnico",
        Rol.Aprendiz => "Aprendiz",
        _ => rol.ToString(),
    };
}
