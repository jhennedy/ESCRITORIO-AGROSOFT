namespace Agrosoft.Core.Auth;

/// <summary>Datos que el usuario introduce en la pantalla de inicio de sesión.</summary>
public sealed record CredencialesLogin(string Correo, string Contrasena)
{
    /// <summary>Nunca expone la contraseña en registros ni en el depurador.</summary>
    public override string ToString() => $"CredencialesLogin {{ Correo = {Correo} }}";
}
