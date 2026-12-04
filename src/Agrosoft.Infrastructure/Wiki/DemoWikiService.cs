using Agrosoft.Core.Wiki;

namespace Agrosoft.Infrastructure.Wiki;

/// <summary>
/// Wiki EPA SIMULADA en memoria con MOCK_ARTICULOS de WikiAgronomica.tsx.
/// Se reemplazará por la API cuando el backend exponga la base de conocimiento.
/// </summary>
public sealed class DemoWikiService : IWikiService
{
    private readonly Lock _candado = new();
    private readonly List<ArticuloWiki> _articulos =
    [
        new("w1", "Control integrado de plagas en tomate", "Plagas", "Tomate",
            "Estrategias preventivas y curativas para el manejo de plagas comunes en el cultivo de tomate.",
            """
            ## Introducción

            El control integrado de plagas (CIP) es una estrategia que combina métodos biológicos, culturales y químicos para minimizar el daño causado por insectos y ácaros en el cultivo de tomate.

            ## Principales plagas

            **Mosca blanca (Bemisia tabaci):** Insecto que se alimenta de la savia y transmite virus. Se controla con trampas amarillas y aplicación de aceite de neem.

            **Áfidos (Aphididae):** Colonias que deforman brotes. Control con predadores naturales como Chrysoperla carnea.

            **Trips (Frankliniella occidentalis):** Raspan tejidos y transmiten TSWV. Usar azul trampas y spinosad.

            ## Medidas preventivas

            - Rotación de cultivos cada ciclo
            - Monitoreo semanal con trampas cromáticas
            - Eliminación de residuos de cosecha
            - Uso de variedades resistentes

            ## Umbrales de acción

            Aplicar medidas de control cuando se superen:
            - 3 mosca blanca por hoja
            - 5 áfidos por brote terminal
            - 2 trips por flor
            """,
            "Laura Gómez", new DateOnly(2026, 7, 15), true, 142),
        new("w2", "Riego por goteo: instalación y mantenimiento", "Riego", "General",
            "Guía completa para diseñar, instalar y mantener sistemas de riego por goteo en unidades productivas.",
            """
            ## ¿Qué es el riego por goteo?

            El riego por goteo es un sistema de irrigación que suministra agua directamente a la zona radicular de las plantas, minimizando pérdidas por evaporación.

            ## Ventajas

            - Ahorro de agua del 40–60% respecto al riego tradicional
            - Menor presión de enfermedades fungosas
            - Fertirrigación integrada
            - Reducción de malezas

            ## Componentes del sistema

            1. **Fuente de agua** — depósito o red de suministro
            2. **Bomba** — presuriza el sistema (1–2 bar)
            3. **Filtros** — eliminan partículas (malla 120 mesh)
            4. **Goteros** — caudal 1–4 L/h según cultivo

            ## Mantenimiento preventivo

            - Limpiar filtros cada 15 días
            - Revisar goteros obstruidos mensualmente
            - Purgar laterales al inicio de cada ciclo
            - Analizar agua fuente bimensualmente
            """,
            "Carlos Mendoza", new DateOnly(2026, 7, 28), true, 98),
        new("w3", "Fertilización foliar en hortalizas", "Fertilización", "Hortalizas",
            "Principios y recomendaciones para la aplicación foliar de nutrientes en cultivos hortícolas.",
            """
            ## Bases de la fertilización foliar

            La fertilización foliar complementa la nutrición radicular mediante la absorción de nutrientes a través de estomas y cutícula.

            ## Nutrientes prioritarios vía foliar

            - **Calcio:** Previene tip burn y pudrición apical. Aplicar como nitrato de calcio 0.4%
            - **Boro:** Esencial en fructificación. Usar bórax 0.1%
            - **Zinc:** Activa enzimas. Aplicar quelato de zinc 0.2%
            - **Magnesio:** Componente clorofila. Sulfato de magnesio 0.5%

            ## Condiciones óptimas de aplicación

            - Temperatura: 15–25 °C
            - Humedad relativa: 60–80%
            - Sin viento fuerte
            - Horario: mañana temprano o tarde

            ## Precauciones

            No mezclar productos sin verificar compatibilidad. Siempre hacer prueba en pocas plantas antes de aplicación masiva.
            """,
            "Laura Gómez", new DateOnly(2026, 8, 1), true, 67),
        new("w4", "Mildiu polvoroso en lechuga: identificación y manejo", "Enfermedades", "Lechuga",
            "Cómo identificar, prevenir y tratar el mildiu polvoroso en cultivos de lechuga y hortalizas de hoja.",
            """
            ## Agente causal

            Bremiamia lactucae, hongo oomiceto que afecta principalmente lechuga y otras compuestas.

            ## Síntomas

            - Manchas amarillas en el haz
            - Esporulación grisácea en el envés
            - Necrosis en estadios avanzados
            - Mayor incidencia con alta humedad y temperaturas de 10–15 °C

            ## Manejo

            **Cultural:**
            - Espaciamiento adecuado entre plantas
            - Riego matutino para secado diurno
            - Eliminación de material enfermo

            **Biológico:**
            - Bacillus subtilis (Serenade) — preventivo
            - Trichoderma harzianum — en suelo

            **Químico:**
            - Mandipropamid 250 SC
            - Metalaxil + mancozeb
            - Respetar períodos de carencia
            """,
            "Diego Hernández", new DateOnly(2026, 8, 5), true, 83),
        new("w5", "Buenas prácticas agrícolas (BPA) en producción hortícola", "Buenas prácticas", "Hortalizas",
            "Marco de referencia de las BPA aplicadas a producción hortícola en el centro SENA.",
            """
            ## ¿Qué son las BPA?

            Las Buenas Prácticas Agrícolas (BPA) son un conjunto de principios, normas y recomendaciones técnicas para la producción, procesamiento y transporte de alimentos inocuos y saludables.

            ## Áreas de aplicación

            ### Agua
            - Analizar fuentes de agua bimensualmente
            - No regar con agua contaminada
            - Usar sistemas de riego eficientes

            ### Suelo
            - Análisis de suelo anual
            - Rotación de cultivos
            - Compostaje de residuos orgánicos

            ### Insumos
            - Solo usar plaguicidas registrados ICA
            - Respetar periodos de carencia
            - Registro de aplicaciones

            ### Trazabilidad
            - Registrar todas las operaciones
            - Identificar lotes de producción
            - Conservar registros 2 años
            """,
            "Carlos Mendoza", new DateOnly(2026, 8, 8), true, 115),
        new("w6", "Calendario de siembra para el Huila", "Siembra", "General",
            "Recomendaciones de épocas de siembra según el régimen de lluvias del departamento del Huila.",
            """
            ## Régimen de lluvias en el Huila

            El Huila presenta un régimen bimodal de lluvias con períodos de mayor precipitación en abril–mayo y octubre–noviembre.

            ## Épocas recomendadas por cultivo

            | Cultivo | Siembra 1 | Siembra 2 |
            |---------|-----------|----------|
            | Tomate | Ene–Feb | Jul–Ago |
            | Lechuga | Todo el año | — |
            | Maíz | Feb–Mar | Ago–Sep |
            | Fríjol | Mar–Abr | Sep–Oct |
            | Pimentón | Ene–Feb | Jul–Ago |

            ## Consideraciones de altitud

            - **< 1000 msnm:** Cultivos tropicales, mayor riesgo de plagas
            - **1000–2000 msnm:** Zona ideal para hortalizas
            - **> 2000 msnm:** Cultivos de clima frío, ciclos más largos
            """,
            "Laura Gómez", new DateOnly(2026, 8, 9), true, 54),
    ];

    public IReadOnlyList<string> Categorias { get; } =
        ["Cultivos", "Plagas", "Enfermedades", "Riego", "Fertilización", "Tratamientos", "Siembra", "Cosecha", "Buenas prácticas"];

    public Task<IReadOnlyList<ArticuloWiki>> ObtenerArticulosAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ArticuloWiki>>(_articulos.ToList());
        }
    }

    public Task<ArticuloWiki> GuardarArticuloAsync(ArticuloWiki articulo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(articulo);
        lock (_candado)
        {
            var indice = _articulos.FindIndex(a => a.Id == articulo.Id);
            if (indice >= 0)
            {
                _articulos[indice] = articulo;
                return Task.FromResult(articulo);
            }

            if (string.IsNullOrEmpty(articulo.Id))
            {
                articulo = articulo with { Id = $"w-{Guid.NewGuid():N}"[..10] };
            }

            // Los artículos nuevos quedan primero, como en el prototipo.
            _articulos.Insert(0, articulo);
            return Task.FromResult(articulo);
        }
    }

    public Task EliminarArticuloAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _articulos.RemoveAll(a => a.Id == id);
            return Task.CompletedTask;
        }
    }
}
