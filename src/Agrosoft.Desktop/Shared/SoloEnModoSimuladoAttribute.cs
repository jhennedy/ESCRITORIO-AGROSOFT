namespace Agrosoft.Desktop.Shared;

/// <summary>
/// Marca un parámetro de constructor de una página cuyo servicio solo se usa cuando los datos propios de la página son
/// simulados (por ejemplo, el egreso de demostración en Finanzas que registra Inventario en modo simulado). El Shell no
/// lo tiene en cuenta para mostrar «Datos de demostración»: con datos reales la página no lo usa.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class SoloEnModoSimuladoAttribute : Attribute;
