using Agrosoft.Core.Production;

namespace Agrosoft.Infrastructure.Production;

/// <summary>
/// Cosechas SIMULADAS en memoria con MOCK_COSECHAS de mock.ts. Se reemplazará por la API de producción.
/// </summary>
public sealed class DemoCosechasService : ICosechasService
{
    private readonly Lock _candado = new();

    private readonly List<Cosecha> _cosechas =
    [
        new("1", "1", "Cultivo de Tomate Norte", "Tomate Cherry", 350, "kg", new DateOnly(2026, 7, 25), "Andrés Torres", CalidadCosecha.Excelente,
            "Color uniforme, tamaño calibre 38-45mm. Sin defectos visibles."),
        new("2", "2", "Invernadero Principal", "Pepino", 480, "kg", new DateOnly(2026, 7, 28), "Laura Gómez", CalidadCosecha.Buena,
            "Calibre estándar. 12% con marcas menores sin afectar calidad comercial."),
        new("3", "5", "Cultivo de Lechuga Sur", "Lechuga Romana", 620, "unidades", new DateOnly(2026, 8, 2), "Diego Hernández", CalidadCosecha.Buena,
            "Peso promedio 380g por unidad. Buena compactación del cogollo."),
        new("4", "4", "Vivero Agrosoft", "Plántulas Tomate", 1800, "unidades", new DateOnly(2026, 8, 5), "Patricia Ruiz", CalidadCosecha.Excelente,
            "Plántulas de 4 semanas, 15-18cm altura, vigorosas y sanas."),
        new("5", "1", "Cultivo de Tomate Norte", "Tomate Chonto", 210, "kg", new DateOnly(2026, 8, 8), "Andrés Torres", CalidadCosecha.Regular,
            "Producción afectada por la incidencia de áfidos. Se recupera gradualmente."),
        new("LP-012", "1", "Pancoger", "Fríjol cargamanto", 120, "kg", new DateOnly(2026, 11, 1), "Laura Gómez", CalidadCosecha.Excelente,
            "Grano uniforme y seco, sin daño por plagas.", "lot-1", "sub-1a", "crop-1"),
        new("LP-014", "1", "Pancoger", "Maíz amarillo", 200, "kg", new DateOnly(2026, 11, 2), "Andrés Ruiz", CalidadCosecha.Buena,
            "Mazorcas bien llenas, humedad adecuada.", "lot-1", "sub-1b", "crop-2"),
        new("LP-015", "3", "Hortalizas", "Tomate chonto", 150, "kg", new DateOnly(2026, 11, 4), "Laura Gómez", CalidadCosecha.Excelente, "Calibre homogéneo."),
        new("LP-016", "3", "Hortalizas", "Tomate chonto", 90, "kg", new DateOnly(2026, 11, 5), "Patricia Ruiz", CalidadCosecha.Regular, "Segunda calidad."),
    ];

    public Task<IReadOnlyList<Cosecha>> ObtenerCosechasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Cosecha>>(_cosechas.ToList());
        }
    }

    public Task<Cosecha> GuardarCosechaAsync(Cosecha cosecha, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cosecha);
        lock (_candado)
        {
            var indice = _cosechas.FindIndex(c => c.Id == cosecha.Id);
            if (indice >= 0)
            {
                _cosechas[indice] = cosecha;
                return Task.FromResult(cosecha);
            }

            if (string.IsNullOrEmpty(cosecha.Id))
            {
                cosecha = cosecha with { Id = $"c-{Guid.NewGuid():N}"[..10] };
            }

            _cosechas.Insert(0, cosecha);
            return Task.FromResult(cosecha);
        }
    }

    public Task EliminarCosechaAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _cosechas.RemoveAll(c => c.Id == id);
        }

        return Task.CompletedTask;
    }
}
