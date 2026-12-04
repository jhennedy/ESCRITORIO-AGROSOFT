using Agrosoft.Core.Common;
namespace Agrosoft.Core.Auth;

/// <summary>Catálogo de errores de autenticación. El de credenciales usa el mensaje del prototipo.</summary>
public static class ErroresAutenticacion
{
    public static readonly Error CredencialesInvalidas = new(
        "auth.credenciales_invalidas",
        "Correo o contraseña incorrectos. Verifica tus datos e intenta de nuevo.");

    public static readonly Error CuentaInactiva = new(
        "auth.cuenta_inactiva",
        "Tu cuenta está inactiva o pendiente de aprobación. Contacta a un administrador.");

    /// <summary>Registro público con el correo verificado: falta que un administrador active la cuenta.</summary>
    public static readonly Error PendienteAprobacion = new(
        "auth.pendiente_aprobacion",
        "Tu cuenta está pendiente de aprobación. Un administrador debe activarla antes de que puedas iniciar sesión.");

    public static readonly Error CorreoNoVerificado = new(
        "auth.correo_no_verificado",
        "Debes verificar tu correo con el código que te enviamos antes de iniciar sesión.");

    public static readonly Error RolNoAsignado = new(
        "auth.rol_no_asignado",
        "Tu cuenta no tiene un rol válido asignado. Contacta a un administrador.");

    public static readonly Error ServidorNoDisponible = new(
        "auth.servidor_no_disponible",
        "No se pudo conectar con el servidor de Agrosoft. Verifica tu conexión o que la API esté en ejecución.");

    public static readonly Error TiempoAgotado = new(
        "auth.tiempo_agotado",
        "El servidor tardó demasiado en responder. Intenta de nuevo en unos momentos.");

    public static readonly Error EndpointNoDisponible = new(
        "auth.endpoint_no_disponible",
        "No se encontró el servicio de inicio de sesión en el servidor. Verifica la dirección de la API (Api:BaseUrl) en appsettings.json.");

    public static readonly Error ErrorServidor = new(
        "auth.error_servidor",
        "El servidor encontró un error al procesar la solicitud. Intenta de nuevo más tarde.");

    public static readonly Error RespuestaInvalida = new(
        "auth.respuesta_invalida",
        "La respuesta del servidor no tiene el formato esperado.");

    public static readonly Error ConfiguracionInvalida = new(
        "auth.configuracion_invalida",
        "La autenticación no está configurada correctamente. Revisa appsettings.json.");

    public static readonly Error Desconocido = new(
        "auth.desconocido",
        "Ocurrió un error inesperado al iniciar sesión. Intenta de nuevo.");
}
