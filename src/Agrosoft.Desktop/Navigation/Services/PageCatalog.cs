using Agrosoft.Core.Security;
using Agrosoft.Desktop.Navigation.Models;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Catálogo de páginas. Títulos de PAGE_LABELS (Layout.tsx) y módulos de PAGE_MODULE (permissions.ts).
/// </summary>
public static class PageCatalog
{
    private static readonly Dictionary<PageKey, PageDefinition> Paginas = new PageDefinition[]
    {
        new(PageKey.Dashboard, "Dashboard", null, "LayoutDashboard", "Resumen general de la operación agrícola."),

        new(PageKey.Unidades, "Unidades Productivas", ModuloSistema.Territorio, "Map",
            "Unidades productivas, lotes, sublotes y cultivos."),
        new(PageKey.DetalleUnidad, "Detalle de Unidad", ModuloSistema.Territorio, "Map",
            "Lotes, sublotes, cultivos, mapa y rotación de la unidad.", PageKey.Unidades),
        new(PageKey.Calendario, "Calendario y Tareas", ModuloSistema.Territorio, "CalendarDays",
            "Tareas programadas por unidad productiva."),

        new(PageKey.Actividades, "Actividades", ModuloSistema.Actividades, "ClipboardList",
            "Registro y seguimiento de labores de campo."),

        new(PageKey.Incidencias, "Contingencias", ModuloSistema.Fitosanitario, "TriangleAlert",
            "Plagas, enfermedades e incidentes del cultivo.", PageKey.Tratamientos),
        new(PageKey.Tratamientos, "Tratamientos", ModuloSistema.Fitosanitario, "ShieldAlert",
            "Control fitosanitario: tratamientos y aprobaciones."),

        new(PageKey.Sensores, "Sensores IoT", ModuloSistema.Sensores, "Radio", "Monitoreo de sensores en tiempo real."),

        new(PageKey.Inventario, "Inventario", ModuloSistema.Inventario, "Package",
            "Insumos, herramientas y movimientos de bodega."),
        new(PageKey.RegistrarInsumo, "Registrar insumo o herramienta", ModuloSistema.Inventario, "Package",
            "Alta de insumos, herramientas y activos.", PageKey.Inventario),
        new(PageKey.DetalleInsumo, "Detalle de insumo", ModuloSistema.Inventario, "Package",
            "Stock, conversión, movimientos y reservas del insumo.", PageKey.Inventario),
        new(PageKey.DetalleHerramienta, "Detalle de herramienta", ModuloSistema.Inventario, "Wrench",
            "Uso, depreciación y estado de la herramienta.", PageKey.Inventario),

        new(PageKey.Cosechas, "Cosechas", ModuloSistema.Produccion, "ChartColumn", "Producción y registro de cosechas."),
        new(PageKey.Ventas, "Ventas", ModuloSistema.Ventas, "ShoppingCart", "Ventas, clientes y facturación."),
        new(PageKey.NuevaVenta, "Ventas", ModuloSistema.Ventas, "ShoppingCart", "Nueva venta.", PageKey.Ventas),
        new(PageKey.DetalleVenta, "Ventas", ModuloSistema.Ventas, "ShoppingCart", "Detalle de la venta.", PageKey.Ventas),
        new(PageKey.Factura, "Ventas", ModuloSistema.Ventas, "ShoppingCart", "Factura de la venta.", PageKey.Ventas),

        new(PageKey.Finanzas, "Finanzas", ModuloSistema.Finanzas, "Wallet", "Ingresos, egresos y metas de producción."),
        new(PageKey.RegistrarTransaccion, "Registrar transacción", ModuloSistema.Finanzas, "Wallet",
            "Registro manual de ingresos y egresos.", PageKey.Finanzas),
        new(PageKey.Metas, "Metas de producción", ModuloSistema.Finanzas, "Wallet",
            "Avance de las metas de producción.", PageKey.Finanzas),

        new(PageKey.Usuarios, "Usuarios", ModuloSistema.Usuarios, "Users", "Gestión de usuarios y programas de formación."),
        new(PageKey.RolesPermisos, "Roles y permisos", ModuloSistema.Roles, "Settings", "Matriz de permisos por rol."),

        new(PageKey.Wiki, "Wiki EPA", ModuloSistema.Wiki, "BookOpen", "Base de conocimiento agronómico."),
        new(PageKey.Reportes, "Reportes", ModuloSistema.Reportes, "ChartColumn", "Reportes y trazabilidad."),
        new(PageKey.Notificaciones, "Notificaciones", null, "Bell", "Alertas de sensores, inventario, tareas e incidencias."),
        new(PageKey.Perfil, "Mi Perfil", null, "User", "Datos personales y seguridad de la cuenta."),
        new(PageKey.Configuracion, "Configuración", null, "Settings", "Preferencias de la aplicación."),
    }.ToDictionary(p => p.Clave);

    public static PageDefinition Obtener(PageKey clave) => Paginas[clave];

    public static IReadOnlyCollection<PageDefinition> Todas => Paginas.Values;
}
