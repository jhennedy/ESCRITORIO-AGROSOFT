using Agrosoft.Core.Users;

namespace Agrosoft.Core.Security;

/// <summary>
/// Matriz de permisos traducida de permissions.ts (función canRole) del prototipo de Figma Make.
/// </summary>
/// <remarks>
/// Fiel al prototipo: el módulo <see cref="ModuloSistema.Roles"/> no está asignado a ningún rol,
/// por lo que nadie puede verlo todavía (pendiente de confirmar con producto).
/// La API debe aplicar su propia autorización; esta matriz solo controla la interfaz.
/// </remarks>
public sealed class PermissionService : IPermissionService
{
    private static readonly HashSet<ModuloSistema> ModulosAdministrador =
    [
        ModuloSistema.Usuarios, ModuloSistema.Territorio, ModuloSistema.Actividades, ModuloSistema.Inventario,
        ModuloSistema.Produccion, ModuloSistema.Ventas, ModuloSistema.Finanzas, ModuloSistema.Sensores,
        ModuloSistema.Wiki, ModuloSistema.Fitosanitario, ModuloSistema.Reportes,
    ];

    private static readonly HashSet<ModuloSistema> ModulosTecnico =
    [
        ModuloSistema.Territorio, ModuloSistema.Actividades, ModuloSistema.Inventario, ModuloSistema.Produccion,
        ModuloSistema.Ventas, ModuloSistema.Sensores, ModuloSistema.Wiki, ModuloSistema.Fitosanitario,
        ModuloSistema.Reportes,
    ];

    private static readonly HashSet<ModuloSistema> ModulosAprendiz =
    [
        ModuloSistema.Territorio, ModuloSistema.Actividades, ModuloSistema.Inventario, ModuloSistema.Produccion,
        ModuloSistema.Sensores, ModuloSistema.Wiki, ModuloSistema.Fitosanitario,
    ];

    private static readonly HashSet<ModuloSistema> ModulosEscrituraTecnico =
    [
        ModuloSistema.Territorio, ModuloSistema.Actividades, ModuloSistema.Inventario, ModuloSistema.Produccion,
        ModuloSistema.Ventas, ModuloSistema.Wiki, ModuloSistema.Fitosanitario, ModuloSistema.Reportes,
    ];

    public bool Puede(Rol rol, ModuloSistema modulo, AccionPermiso accion) => rol switch
    {
        // Administrador: todo en sus módulos; "aprobar" solo en actividades y fitosanitario.
        Rol.Administrador => ModulosAdministrador.Contains(modulo)
            && (accion != AccionPermiso.Aprobar
                || modulo is ModuloSistema.Actividades or ModuloSistema.Fitosanitario),

        // Encargado técnico: ver sus módulos; crear/editar solo en los de escritura; nunca eliminar ni aprobar.
        Rol.Tecnico => ModulosTecnico.Contains(modulo)
            && (accion == AccionPermiso.Ver
                || (accion is AccionPermiso.Crear or AccionPermiso.Editar && ModulosEscrituraTecnico.Contains(modulo))),

        // Aprendiz: solo lectura.
        Rol.Aprendiz => accion == AccionPermiso.Ver && ModulosAprendiz.Contains(modulo),

        _ => false,
    };

    public bool PuedeVer(Rol rol, ModuloSistema modulo) => Puede(rol, modulo, AccionPermiso.Ver);
}
