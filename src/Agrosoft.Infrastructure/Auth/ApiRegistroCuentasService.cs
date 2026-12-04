using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Auth;

/// <summary>
/// Registro público real contra la API NestJS (VerificacionCorreoService del backend):
/// POST auth/register → la cuenta queda "pendiente" y llega un código de 6 caracteres al correo;
/// POST auth/verificar-correo → la cuenta queda "activa"; POST auth/reenviar-codigo → código nuevo.
/// Los textos de error del backend son los mismos del prototipo y se muestran tal cual.
/// </summary>
/// <remarks>Contrato documentado en docs/api/autenticacion.md («Registro de cuentas»).</remarks>
public sealed class ApiRegistroCuentasService(IApiClient api) : IRegistroCuentasService
{
    /// <summary>Programas del formulario de Figma → enum ProgramaFormacionNombre del backend.</summary>
    private static readonly Dictionary<string, string> Programas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Análisis y desarrollo de software"] = "ADSO",
        ["ADSO"] = "ADSO",
        ["Agricultores"] = "AGRICULTORES",
        ["AGRICULTORES"] = "AGRICULTORES",
    };

    public bool EsSimulado => false;

    /// <summary>No se usa con la API: el registro ocurre en <see cref="SolicitarCodigoAsync"/>.</summary>
    public Task<bool> RegistrarAsync(SolicitudRegistro solicitud, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task SolicitarCodigoAsync(SolicitudRegistro solicitud, string contrasena, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        return api.EnviarAsync(HttpMethod.Post, ApiEndpoints.AuthRegistro, CrearCuerpo(solicitud, contrasena), cancellationToken);
    }

    public Task VerificarCodigoAsync(string correo, string codigo, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Post, ApiEndpoints.AuthVerificarCorreo,
            new VerificarCorreoRequestDto(Normalizar(correo), codigo.Trim().ToUpperInvariant()), cancellationToken);

    public Task ReenviarCodigoAsync(string correo, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Post, ApiEndpoints.AuthReenviarCodigo, new CorreoRequestDto(Normalizar(correo)), cancellationToken);

    /// <summary>
    /// Traduce el formulario al CreateUsuarioDto. Valida antes lo que el backend exige y Figma deja opcional,
    /// para mostrar un mensaje claro en lugar del error técnico de validación (ver RG1–RG2 en autenticacion.md).
    /// </summary>
    internal static RegistroRequestDto CrearCuerpo(SolicitudRegistro s, string contrasena)
    {
        var identificacion = SinEspacios(s.Identificacion);
        if (identificacion.Length == 0)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("La identificación es obligatoria."));
        }

        var rol = s.Rol.Trim().ToLowerInvariant() switch
        {
            "productor" or "tecnico" or "encargado_tecnico" => "ENCARGADO_TECNICO",
            _ => "APRENDIZ",
        };

        string? programa = null;
        if (!string.IsNullOrWhiteSpace(s.ProgramaFormacion) && !Programas.TryGetValue(s.ProgramaFormacion.Trim(), out programa))
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("Selecciona un programa de formación de la lista."));
        }

        int? ficha = null;
        if (!string.IsNullOrWhiteSpace(s.IdFicha))
        {
            ficha = int.TryParse(SinEspacios(s.IdFicha), NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
                ? numero
                : throw new ServicioDatosException(ErroresDatos.Invalido("El ID de ficha debe ser un número entero."));
        }

        if (rol == "APRENDIZ" && programa is null)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("El programa de formación es obligatorio para un Aprendiz."));
        }

        if (rol == "APRENDIZ" && ficha is null)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("El ID de ficha es obligatorio para un Aprendiz."));
        }

        var telefono = SinEspacios(s.Telefono);
        return new RegistroRequestDto(
            s.Nombre.Trim(), s.Apellido.Trim(), identificacion, Normalizar(s.Correo), contrasena,
            telefono.Length == 0 ? null : telefono, rol, programa, ficha,
            string.IsNullOrWhiteSpace(s.Foto) ? null : s.Foto);
    }

    private static string Normalizar(string correo) => correo.Trim().ToLowerInvariant();

    private static string SinEspacios(string? texto) => string.Concat((texto ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
}
