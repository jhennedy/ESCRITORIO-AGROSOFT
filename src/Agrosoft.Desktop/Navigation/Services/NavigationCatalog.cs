using Agrosoft.Core.Security;
using Agrosoft.Desktop.Navigation.Models;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Estructura del menú lateral, traducida de NAV_GROUPS, GENERAL_GROUPS, CROP_GROUPS y DIRECT_NAV (Layout.tsx).
/// </summary>
public static class NavigationCatalog
{
    /// <summary>
    /// Grupos principales. Los de modo Cultivo aparecen al seleccionar un cultivo activo.
    /// Excepción al prototipo (pedida por el equipo el 2026-12-09): «Producción y cosecha» y «Ventas» también se muestran en
    /// modo general, para llegar a ellas sin elegir un cultivo. Sin cultivo activo, esas páginas muestran todos los registros.
    /// </summary>
    public static IReadOnlyList<NavEntryDefinition> Grupos { get; } =
    [
        new("territory", "Territorio y cultivo", "Map", PageKey.Unidades, ModuloSistema.Territorio, ModoNavegacion.General | ModoNavegacion.Cultivo),
        new("field-work", "Actividades", "ClipboardList", PageKey.Actividades, ModuloSistema.Actividades, ModoNavegacion.Cultivo),
        new("phytosanitary", "Control fitosanitario", "ShieldAlert", PageKey.Tratamientos, ModuloSistema.Fitosanitario, ModoNavegacion.Cultivo),
        new("iot", "Sensores", "Radio", PageKey.Sensores, ModuloSistema.Sensores, ModoNavegacion.Cultivo),
        new("inventory", "Inventario", "Package", PageKey.Inventario, ModuloSistema.Inventario, ModoNavegacion.General),
        new("production", "Producción y cosecha", "ChartColumn", PageKey.Cosechas, ModuloSistema.Produccion, ModoNavegacion.General | ModoNavegacion.Cultivo),
        new("commercial", "Ventas", "ShoppingCart", PageKey.Ventas, ModuloSistema.Ventas, ModoNavegacion.General | ModoNavegacion.Cultivo),
        new("finance", "Finanzas y metas", "Wallet", PageKey.Finanzas, ModuloSistema.Finanzas, ModoNavegacion.General),
        new("security", "Usuarios", "Users", PageKey.Usuarios, ModuloSistema.Usuarios, ModoNavegacion.General),

        // En el prototipo "Roles y permisos" no pertenece a GENERAL_GROUPS ni a CROP_GROUPS.
        new("roles", "Roles y permisos", "Settings", PageKey.RolesPermisos, ModuloSistema.Roles, ModoNavegacion.Ninguno),
    ];

    /// <summary>Accesos directos que solo se muestran en modo general.</summary>
    public static IReadOnlyList<NavEntryDefinition> Directos { get; } =
    [
        new("wiki", "Wiki EPA", "BookOpen", PageKey.Wiki, ModuloSistema.Wiki, ModoNavegacion.General),
        new("reports", "Reportes", "ChartColumn", PageKey.Reportes, ModuloSistema.Reportes, ModoNavegacion.General),
    ];

    /// <summary>Opciones fijas de la parte inferior del menú.</summary>
    public static IReadOnlyList<NavEntryDefinition> Inferiores { get; } =
    [
        new("configuracion", "Configuración", "Settings", PageKey.Configuracion, null, ModoNavegacion.General | ModoNavegacion.Cultivo),
        new("perfil", "Mi Perfil", "User", PageKey.Perfil, null, ModoNavegacion.General | ModoNavegacion.Cultivo),
    ];
}
