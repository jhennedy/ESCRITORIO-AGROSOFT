namespace Agrosoft.Infrastructure.Configuration;

/// <summary>Proveedor de autenticación que se registra en el contenedor de dependencias.</summary>
public enum ProveedorAutenticacion
{
    /// <summary>Autenticación simulada en memoria. SOLO PARA DESARROLLO: no es un mecanismo seguro.</summary>
    Mock,

    /// <summary>Autenticación real contra la API NestJS.</summary>
    Api,
}

/// <summary>Configuración de autenticación (sección "Auth" de appsettings.json).</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public ProveedorAutenticacion Proveedor { get; set; } = ProveedorAutenticacion.Mock;

    public MockAuthOptions Mock { get; set; } = new();
}

/// <summary>
/// Opciones de la autenticación simulada. La contraseña es un valor de desarrollo compartido
/// por los usuarios de prueba; no corresponde a ninguna cuenta real.
/// </summary>
public sealed class MockAuthOptions
{
    /// <summary>Contraseña de desarrollo aceptada para los usuarios simulados.</summary>
    public string ContrasenaDesarrollo { get; set; } = string.Empty;

    /// <summary>Retardo artificial para ver los estados de carga, en milisegundos.</summary>
    public int RetardoSimuladoMs { get; set; } = 700;
}
