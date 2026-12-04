using System.Diagnostics.CodeAnalysis;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Api;

/// <summary>Convierte los DTOs de la API en modelos del dominio de la aplicación.</summary>
public static class UsuarioMapper
{
    /// <summary>Indica si el DTO trae los datos mínimos de identidad (id y correo).</summary>
    public static bool TieneIdentidad([NotNullWhen(true)] UsuarioDto? dto) =>
        dto is not null && !string.IsNullOrWhiteSpace(dto.Id) && !string.IsNullOrWhiteSpace(dto.Correo);

    public static bool TryMapear(UsuarioDto? dto, [NotNullWhen(true)] out Usuario? usuario)
    {
        usuario = null;
        if (!TieneIdentidad(dto) || !TryMapearRol(dto.Rol, out var rol))
        {
            return false;
        }

        usuario = new Usuario(
            dto.Id!,
            dto.Nombre?.Trim() ?? string.Empty,
            dto.Apellido?.Trim() ?? string.Empty,
            dto.Correo!.Trim().ToLowerInvariant(),
            dto.Identificacion ?? string.Empty,
            dto.Telefono ?? string.Empty,
            rol,
            MapearEstado(dto.Estado),
            Foto: string.IsNullOrWhiteSpace(dto.FotoPerfil) ? null : dto.FotoPerfil);
        return true;
    }

    /// <summary>
    /// Valores del enum RolNombre del backend (ADMINISTRADOR, ENCARGADO_TECNICO, APRENDIZ).
    /// También acepta los nombres usados en el prototipo de Figma Make ("admin", "productor").
    /// </summary>
    public static bool TryMapearRol(string? valor, out Rol rol)
    {
        switch (valor?.Trim().ToUpperInvariant())
        {
            case "ADMINISTRADOR":
            case "ADMIN":
                rol = Rol.Administrador;
                return true;
            case "ENCARGADO_TECNICO":
            case "TECNICO":
            case "TÉCNICO":
            case "PRODUCTOR":
                rol = Rol.Tecnico;
                return true;
            case "APRENDIZ":
                rol = Rol.Aprendiz;
                return true;
            default:
                rol = default;
                return false;
        }
    }

    /// <summary>
    /// Solo "activo" (o la ausencia del dato) se considera activo. "inactivo", "pendiente"
    /// o cualquier valor desconocido se tratan como inactivo para no conceder acceso por error.
    /// </summary>
    public static EstadoUsuario MapearEstado(string? valor) =>
        string.IsNullOrWhiteSpace(valor) || string.Equals(valor.Trim(), "activo", StringComparison.OrdinalIgnoreCase)
            ? EstadoUsuario.Activo
            : EstadoUsuario.Inactivo;
}
