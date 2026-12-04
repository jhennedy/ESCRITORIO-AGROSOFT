namespace Agrosoft.Core.Common;

/// <summary>
/// Indica de dónde salen los datos de cada servicio, para no presentar datos simulados como si vinieran de PostgreSQL.
/// </summary>
public interface IOrigenDatos
{
    /// <summary>true si la aplicación está configurada para trabajar con la API real (Datos:Modo = Api).</summary>
    bool ModoApi { get; }

    /// <summary>
    /// true si el servicio (por su interfaz, p. ej. <c>typeof(IUsuariosService)</c>) entrega datos de demostración:
    /// siempre en modo simulado, y en modo API mientras el módulo no tenga implementación real.
    /// </summary>
    bool EsSimulado(Type servicio);
}
