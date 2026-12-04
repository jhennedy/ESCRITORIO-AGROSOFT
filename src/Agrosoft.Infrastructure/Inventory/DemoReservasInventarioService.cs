using Agrosoft.Core.Inventory;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Reservas y catálogos de Inventario SIMULADOS en memoria, con los datos de ReservationsScreen y CatalogsScreen
/// (Inventario.tsx). Se reemplazará por la API cuando el backend exponga reservas y catálogos.
/// </summary>
public sealed class DemoReservasInventarioService : IReservasInventarioService
{
    private readonly Lock _candado = new();

    private readonly List<ReservaInsumo> _insumos =
    [
        new("Herbicida orgánico", 2000, 18000, "ml", "Bodega principal", "Desyerbe manual – Lote 1", "Laura Gómez", new DateOnly(2026, 11, 8), "En uso", 12600),
        new("Guantes de nitrilo", 4, 40, "und", "Bodega principal", "Desyerbe manual – Lote 1", "Laura Gómez", new DateOnly(2026, 11, 8), "En uso", 9800),
        new("Insecticida biológico", 100, 100, "g", "Bodega principal", "Control de cogollero – Lote 1B", "Andrés Ruiz", new DateOnly(2026, 11, 9), "Reservado", 56625),
        new("Fungicida cúprico", 250, 3500, "ml", "Bodega principal", "Reaplicación – Lote 3", "Laura Gómez", new DateOnly(2026, 11, 10), "Reservado", 10625),
    ];

    private readonly List<ReservaHerramienta> _herramientas =
    [
        new("Guadaña a gasolina", 1, 1, 3, "Taller", "Desyerbe manual – Lote 1", "Laura Gómez", new DateOnly(2026, 11, 8), "En uso"),
        new("Bomba de espalda 20 L", 1, 2, 2, "Taller", "Reaplicación – Lote 3", "Laura Gómez", new DateOnly(2026, 11, 10), "Reservado"),
        new("Pala punta redonda", 4, 10, 5, "Taller", "Siembra de fríjol – Lote 2", "Andrés Ruiz", new DateOnly(2026, 11, 13), "Reservado"),
        new("Tijeras de podar", 2, 5, 6, "Taller", "Poda de formación – Frutales", "Andrés Ruiz", new DateOnly(2026, 11, 14), "Reservado"),
    ];

    private readonly Dictionary<TipoCatalogo, List<EntradaCatalogo>> _catalogos = new()
    {
        [TipoCatalogo.Categoria] =
        [
            new("Fungicidas", "Insumo", "Productos para control de enfermedades"),
            new("Fertilizantes", "Insumo", "Abonos y enmiendas"),
            new("Herramienta motorizada", "Herramienta", "Equipos con motor"),
            new("Herramienta manual", "Herramienta", "Palas, machetes y tijeras"),
        ],
        [TipoCatalogo.Proveedor] =
        [
            new("Agroinsumos del Huila", string.Empty, string.Empty),
            new("Ferretería La Granja", string.Empty, string.Empty),
        ],
        [TipoCatalogo.Almacen] =
        [
            new("Bodega principal", "Edificio administrativo", "Almacén general de la finca"),
            new("Cuarto frío", "Junto al invernadero", "Conservación de semillas y biológicos"),
            new("Taller", "Zona de maquinaria", "Herramientas y mantenimiento"),
        ],
    };

    public Task<IReadOnlyList<ReservaInsumo>> ObtenerReservasInsumosAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ReservaInsumo>>(_insumos.ToList());
        }
    }

    public Task<IReadOnlyList<ReservaHerramienta>> ObtenerReservasHerramientasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<ReservaHerramienta>>(_herramientas.ToList());
        }
    }

    public Task ReservarAsync(IEnumerable<ReservaInsumo> insumos, IEnumerable<ReservaHerramienta> herramientas, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(insumos);
        ArgumentNullException.ThrowIfNull(herramientas);
        lock (_candado)
        {
            _insumos.AddRange(insumos);
            _herramientas.AddRange(herramientas);
        }

        return Task.CompletedTask;
    }

    public Task LiberarActividadAsync(string actividadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _insumos.RemoveAll(r => r.ActividadId == actividadId);
            _herramientas.RemoveAll(r => r.ActividadId == actividadId);
        }

        return Task.CompletedTask;
    }

    public Task CambiarEstadoActividadAsync(string actividadId, string estado, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            for (var i = 0; i < _insumos.Count; i++)
            {
                if (_insumos[i].ActividadId == actividadId)
                {
                    _insumos[i] = _insumos[i] with { Estado = estado };
                }
            }

            for (var i = 0; i < _herramientas.Count; i++)
            {
                if (_herramientas[i].ActividadId == actividadId)
                {
                    _herramientas[i] = _herramientas[i] with { Estado = estado };
                }
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EntradaCatalogo>> ObtenerCatalogoAsync(TipoCatalogo tipo, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<EntradaCatalogo>>(_catalogos[tipo].ToList());
        }
    }

    public Task<IReadOnlyList<EntradaCatalogo>> GuardarCatalogoAsync(TipoCatalogo tipo, IReadOnlyList<EntradaCatalogo> entradas, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        lock (_candado)
        {
            _catalogos[tipo] = entradas.ToList();
            return Task.FromResult<IReadOnlyList<EntradaCatalogo>>(_catalogos[tipo].ToList());
        }
    }
}
