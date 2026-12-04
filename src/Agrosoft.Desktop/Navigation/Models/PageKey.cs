namespace Agrosoft.Desktop.Navigation.Models;

/// <summary>Páginas navegables de la aplicación (tipo Page de App.tsx en el prototipo).</summary>
public enum PageKey
{
    Dashboard,

    // Territorio
    Unidades,
    DetalleUnidad,
    Calendario,

    // Actividades
    Actividades,

    // Control fitosanitario
    Incidencias,
    Tratamientos,

    // Sensores
    Sensores,

    // Inventario
    Inventario,
    RegistrarInsumo,
    DetalleInsumo,
    DetalleHerramienta,

    // Producción y ventas
    Cosechas,
    Ventas,
    NuevaVenta,
    DetalleVenta,
    Factura,

    // Finanzas
    Finanzas,
    RegistrarTransaccion,
    Metas,

    // Seguridad
    Usuarios,
    RolesPermisos,

    // Accesos directos y generales
    Wiki,
    Reportes,
    Notificaciones,
    Perfil,
    Configuracion,
}
