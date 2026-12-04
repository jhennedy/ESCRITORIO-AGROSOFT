namespace Agrosoft.Infrastructure.Configuration;

/// <summary>Origen de los datos de los módulos.</summary>
public enum ModoDatos
{
    /// <summary>Datos de demostración en memoria (prototipo de Figma). No se guarda nada.</summary>
    Simulado,

    /// <summary>Datos reales a través de la API NestJS (PostgreSQL). Los módulos aún sin conectar se marcan como demostración.</summary>
    Api,
}

/// <summary>Configuración del origen de datos (sección "Datos" de appsettings.json).</summary>
public sealed class DatosOptions
{
    public const string SectionName = "Datos";

    public ModoDatos Modo { get; set; } = ModoDatos.Simulado;
}
