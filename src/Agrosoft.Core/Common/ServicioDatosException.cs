namespace Agrosoft.Core.Common;

/// <summary>
/// Fallo esperado al consultar o guardar datos (API caída, sin permiso, validación, sesión vencida…).
/// <see cref="Exception.Message"/> es siempre un texto comprensible, listo para mostrarse al usuario.
/// </summary>
public sealed class ServicioDatosException : Exception
{
    public ServicioDatosException()
        : this(ErroresDatos.Desconocido)
    {
    }

    public ServicioDatosException(string message)
        : this(new Error(ErroresDatos.Desconocido.Codigo, message))
    {
    }

    public ServicioDatosException(string message, Exception innerException)
        : this(new Error(ErroresDatos.Desconocido.Codigo, message), innerException)
    {
    }

    public ServicioDatosException(Error error, Exception? innerException = null)
        : base(error?.Mensaje, innerException)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public Error Error { get; }

    /// <summary>Indica si conviene ofrecer «Reintentar» (fallos de conexión o del servidor).</summary>
    public bool EsTransitorio => Error.Codigo is ErroresDatos.CodigoSinConexion or ErroresDatos.CodigoTiempoAgotado or ErroresDatos.CodigoErrorServidor;
}

/// <summary>Errores comunes de acceso a datos, con mensajes en español para el usuario final.</summary>
public static class ErroresDatos
{
    public const string CodigoSinConexion = "datos.sin_conexion";
    public const string CodigoTiempoAgotado = "datos.tiempo_agotado";
    public const string CodigoErrorServidor = "datos.error_servidor";

    public static Error SinConexion { get; } = new(CodigoSinConexion,
        "No se pudo conectar con el servidor de Agrosoft. Verifica tu conexión a internet y que la API esté en funcionamiento.");

    public static Error TiempoAgotado { get; } = new(CodigoTiempoAgotado,
        "El servidor de Agrosoft tardó demasiado en responder. Inténtalo de nuevo en unos segundos.");

    public static Error ErrorServidor { get; } = new(CodigoErrorServidor,
        "El servidor de Agrosoft tuvo un problema al procesar la solicitud. Inténtalo de nuevo más tarde.");

    public static Error SesionVencida { get; } = new("datos.sesion_vencida",
        "Tu sesión expiró o no es válida. Inicia sesión de nuevo.");

    public static Error SinPermiso { get; } = new("datos.sin_permiso",
        "No tienes permiso para realizar esta acción.");

    public static Error NoEncontrado { get; } = new("datos.no_encontrado",
        "El registro solicitado no existe o fue eliminado.");

    public static Error Conflicto { get; } = new("datos.conflicto",
        "La información entra en conflicto con un registro existente.");

    public static Error DatosInvalidos { get; } = new("datos.invalidos",
        "Algunos datos no son válidos. Revisa el formulario.");

    public static Error FuncionNoDisponible { get; } = new("datos.funcion_no_disponible",
        "Esta función todavía no está disponible en el servidor de Agrosoft.");

    public static Error RespuestaInvalida { get; } = new("datos.respuesta_invalida",
        "El servidor devolvió una respuesta que la aplicación no pudo interpretar.");

    public static Error Desconocido { get; } = new("datos.desconocido",
        "No se pudo completar la operación. Inténtalo de nuevo.");

    /// <summary>Error de validación con un mensaje concreto.</summary>
    public static Error Invalido(string mensaje) => new(DatosInvalidos.Codigo, mensaje);
}
