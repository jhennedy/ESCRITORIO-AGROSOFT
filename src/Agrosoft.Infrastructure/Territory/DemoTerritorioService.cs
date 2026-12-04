using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;

namespace Agrosoft.Infrastructure.Territory;

/// <summary>
/// Territorio SIMULADO en memoria con los datos de mock.ts del prototipo
/// (MOCK_UNIDADES, MOCK_LOTES_TERRITORIO, MOCK_SUBLOTES_TERRITORIO, MOCK_CULTIVOS_TERRITORIO).
/// </summary>
/// <remarks>
/// Los cambios duran mientras la aplicación está abierta. Cuando el backend exponga /unidades-productivas,
/// /lotes, /sublotes y /cultivos, se reemplaza por un servicio que use la API con el mismo contrato.
/// Las dependencias que impiden eliminar (actividades, cosechas, ventas, contingencias, tratamientos y sensores)
/// se toman de los registros vinculados del prototipo.
/// </remarks>
public sealed class DemoTerritorioService : ITerritorioService
{
    private readonly Lock _candado = new();
    private readonly List<UnidadProductiva> _unidades =
    [
        new("1", "Pancoger", "Unidad destinada a cultivos de consumo familiar y rotación de granos.", "2", "Laura Gómez",
            EstadoUnidad.Activa, new DateOnly(2026, 1, 15), 3, 4, 2, 1.82),
        new("2", "Frutales", "Área de producción de frutales permanentes y cultivos asociados.", "8", "Andrés Ruiz",
            EstadoUnidad.Activa, new DateOnly(2026, 2, 1), 2, 2, 3, 2.40),
        new("3", "Hortalizas", "Producción intensiva de hortalizas con riego tecnificado.", "2", "Laura Gómez",
            EstadoUnidad.Activa, new DateOnly(2026, 2, 20), 4, 6, 5, 0.95),
        new("4", "Café", "Lote histórico de café actualmente fuera de producción.", null, string.Empty,
            EstadoUnidad.Inactiva, new DateOnly(2025, 11, 10), 1, 0, 0, 0.60),
    ];

    private readonly List<Lote> _lotes =
    [
        CrearLote("lot-1", "1", "Lote 1", EstadoArea.Activo, "Lote principal de Pancoger.", 6240, (2.9300, -75.2800), (2.9300, -75.2791), (2.9306, -75.2791), (2.9306, -75.2800)),
        CrearLote("lot-2", "1", "Lote 2", EstadoArea.Activo, "Lote de rotación semestral.", 7480, (2.9300, -75.2788), (2.9300, -75.2778), (2.9307, -75.2778), (2.9307, -75.2788)),
        CrearLote("lot-3", "1", "Lote 3", EstadoArea.Inactivo, "Lote en descanso y recuperación.", 4480, (2.9292, -75.2800), (2.9292, -75.2793), (2.9298, -75.2793), (2.9298, -75.2800)),
    ];

    private readonly List<Sublote> _sublotes =
    [
        CrearSublote("sub-1a", "lot-1", "Sublote 1A", EstadoArea.Activo, "Sector oriental.", 3010, (2.9300, -75.2800), (2.9300, -75.27955), (2.9306, -75.27955), (2.9306, -75.2800)),
        CrearSublote("sub-1b", "lot-1", "Sublote 1B", EstadoArea.Activo, "Sector occidental.", 3230, (2.9300, -75.27955), (2.9300, -75.2791), (2.9306, -75.2791), (2.9306, -75.27955)),
        CrearSublote("sub-2a", "lot-2", "Sublote 2A", EstadoArea.Activo, "Franja productiva.", 3740, (2.9300, -75.2788), (2.9300, -75.2783), (2.9307, -75.2783), (2.9307, -75.2788)),
        CrearSublote("sub-3a", "lot-3", "Sublote 3A", EstadoArea.Inactivo, "Área en descanso.", 2240, (2.9292, -75.2800), (2.9292, -75.27965), (2.9298, -75.27965), (2.9298, -75.2800)),
    ];

    private readonly List<Cultivo> _cultivos =
    [
        new("crop-1", "1", "lot-1", "sub-1a", "Fríjol", "Leguminosas", new DateOnly(2026, 9, 2), null, EstadoCultivo.Activo, "2", "Fríjol arbustivo.", 412500m),
        new("crop-2", "1", "lot-1", "sub-1b", "Maíz", "Granos", new DateOnly(2026, 9, 15), null, EstadoCultivo.Activo, "8", "Maíz amarillo tradicional.", 286000m),
    ];

    /// <summary>Registros de otros módulos vinculados a un cultivo, lote o sublote (mock.ts).</summary>
    private static readonly (string Tipo, string? LoteId, string? SubloteId, string? CultivoId)[] Vinculos =
    [
        ("actividades", "lot-1", "sub-1a", "crop-1"), ("actividades", "lot-1", "sub-1a", "crop-1"),
        ("actividades", "lot-1", "sub-1b", "crop-2"), ("actividades", "lot-1", "sub-1b", "crop-2"),
        ("cosechas", "lot-1", "sub-1a", "crop-1"), ("cosechas", "lot-1", "sub-1b", "crop-2"),
        ("ventas", "lot-1", "sub-1a", "crop-1"), ("ventas", "lot-1", "sub-1b", "crop-2"), ("ventas", "lot-1", "sub-1b", "crop-2"),
        ("incidencias", "lot-1", "sub-1a", "crop-1"), ("incidencias", "lot-1", "sub-1b", "crop-2"),
        ("tratamientos", "lot-1", "sub-1a", "crop-1"), ("tratamientos", "lot-1", "sub-1b", "crop-2"),
        ("sensores", "lot-1", "sub-1a", "crop-1"), ("sensores", "lot-1", "sub-1b", "crop-2"),
    ];

    private static readonly PersonaResponsable[] Responsables =
    [
        new("1", "Carlos Mendoza"), new("2", "Laura Gómez"), new("3", "Andrés Torres"),
        new("4", "Patricia Ruiz"), new("5", "Diego Hernández"), new("8", "Andrés Ruiz"),
    ];

    public Task<IReadOnlyList<UnidadProductiva>> ObtenerUnidadesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<UnidadProductiva>>(_unidades.ToList());
        }
    }

    public Task<UnidadProductiva?> ObtenerUnidadAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult(_unidades.FirstOrDefault(u => u.Id == unidadId));
        }
    }

    public Task<UnidadProductiva> GuardarUnidadAsync(UnidadProductiva unidad, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        lock (_candado)
        {
            var guardada = string.IsNullOrEmpty(unidad.Id) ? unidad with { Id = NuevoId("unit") } : unidad;
            Reemplazar(_unidades, guardada, u => u.Id == guardada.Id);
            return Task.FromResult(guardada);
        }
    }

    public Task<Result<bool>> EliminarUnidadAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var unidad = _unidades.FirstOrDefault(u => u.Id == unidadId);
            if (unidad is null)
            {
                return Task.FromResult(Result<bool>.Exito(true));
            }

            var lotes = Math.Max(_lotes.Count(l => l.UnidadId == unidadId), unidad.LotesRegistrados);
            if (lotes > 0)
            {
                return Task.FromResult(Fallo($"La unidad no se puede eliminar porque tiene {lotes} lotes. Elimina o mueve primero esos registros."));
            }

            _unidades.Remove(unidad);
            return Task.FromResult(Result<bool>.Exito(true));
        }
    }

    public Task<IReadOnlyList<Lote>> ObtenerLotesAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Lote>>(_lotes.Where(l => l.UnidadId == unidadId).ToList());
        }
    }

    public Task<Lote> GuardarLoteAsync(Lote lote, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lote);
        lock (_candado)
        {
            var guardado = string.IsNullOrEmpty(lote.Id) ? lote with { Id = NuevoId("lot") } : lote;
            Reemplazar(_lotes, guardado, l => l.Id == guardado.Id);
            return Task.FromResult(guardado);
        }
    }

    public Task<Result<bool>> EliminarLoteAsync(string loteId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var detalles = Detalles(
                (_sublotes.Count(s => s.LoteId == loteId), "sublotes"),
                (_cultivos.Count(c => c.LoteId == loteId), "cultivos"),
                (Vinculos.Count(v => v.Tipo == "sensores" && v.LoteId == loteId), "sensores"));
            if (detalles.Length > 0)
            {
                return Task.FromResult(Fallo($"El lote no se puede eliminar porque tiene {detalles}. Elimina o mueve primero esos registros."));
            }

            _lotes.RemoveAll(l => l.Id == loteId);
            return Task.FromResult(Result<bool>.Exito(true));
        }
    }

    public Task<IReadOnlyList<Sublote>> ObtenerSublotesAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var lotes = _lotes.Where(l => l.UnidadId == unidadId).Select(l => l.Id).ToHashSet();
            return Task.FromResult<IReadOnlyList<Sublote>>(_sublotes.Where(s => lotes.Contains(s.LoteId)).ToList());
        }
    }

    public Task<Sublote> GuardarSubloteAsync(Sublote sublote, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sublote);
        lock (_candado)
        {
            var guardado = string.IsNullOrEmpty(sublote.Id) ? sublote with { Id = NuevoId("sub") } : sublote;
            Reemplazar(_sublotes, guardado, s => s.Id == guardado.Id);
            return Task.FromResult(guardado);
        }
    }

    public Task<Result<bool>> EliminarSubloteAsync(string subloteId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var detalles = Detalles(
                (_cultivos.Count(c => c.SubloteId == subloteId), "cultivos"),
                (Vinculos.Count(v => v.Tipo == "sensores" && v.SubloteId == subloteId), "sensores"));
            if (detalles.Length > 0)
            {
                return Task.FromResult(Fallo($"El sublote no se puede eliminar porque tiene {detalles}. Elimina o mueve primero esos registros."));
            }

            _sublotes.RemoveAll(s => s.Id == subloteId);
            return Task.FromResult(Result<bool>.Exito(true));
        }
    }

    public Task<IReadOnlyList<Cultivo>> ObtenerCultivosAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Cultivo>>(_cultivos.Where(c => c.UnidadId == unidadId).ToList());
        }
    }

    public Task<Cultivo> GuardarCultivoAsync(Cultivo cultivo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cultivo);
        lock (_candado)
        {
            var guardado = string.IsNullOrEmpty(cultivo.Id) ? cultivo with { Id = NuevoId("crop") } : cultivo;
            Reemplazar(_cultivos, guardado, c => c.Id == guardado.Id);
            return Task.FromResult(guardado);
        }
    }

    public Task<Result<bool>> EliminarCultivoAsync(string cultivoId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            int Contar(string tipo) => Vinculos.Count(v => v.Tipo == tipo && v.CultivoId == cultivoId);
            var detalles = Detalles(
                (Contar("actividades"), "actividades"), (Contar("cosechas"), "cosechas"), (Contar("ventas"), "ventas"),
                (Contar("incidencias"), "incidencias"), (Contar("tratamientos"), "tratamientos"));
            if (detalles.Length > 0)
            {
                return Task.FromResult(Fallo($"El cultivo no se puede eliminar porque tiene {detalles}. Elimina o mueve primero esos registros."));
            }

            _cultivos.RemoveAll(c => c.Id == cultivoId);
            return Task.FromResult(Result<bool>.Exito(true));
        }
    }

    public Task<ContextoCultivo?> ObtenerContextoCultivoAsync(string cultivoId, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var cultivo = _cultivos.FirstOrDefault(c => c.Id == cultivoId);
            var unidad = cultivo is null ? null : _unidades.FirstOrDefault(u => u.Id == cultivo.UnidadId);
            var lote = cultivo is null ? null : _lotes.FirstOrDefault(l => l.Id == cultivo.LoteId);
            var sublote = cultivo?.SubloteId is { } subloteId ? _sublotes.FirstOrDefault(s => s.Id == subloteId) : null;
            if (cultivo is null || unidad is null || lote is null || (cultivo.SubloteId is not null && sublote is null))
            {
                return Task.FromResult<ContextoCultivo?>(null);
            }

            return Task.FromResult<ContextoCultivo?>(new ContextoCultivo(
                cultivo.Id, cultivo.Nombre, unidad.Id, unidad.Nombre, lote.Id, lote.Nombre, sublote?.Id, sublote?.Nombre));
        }
    }

    public Task<IReadOnlyList<PersonaResponsable>> ObtenerResponsablesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PersonaResponsable>>(Responsables);

    private static Result<bool> Fallo(string mensaje) => Result<bool>.Fallo(new Error("territorio.dependencias", mensaje));

    private static string Detalles(params (int Cantidad, string Etiqueta)[] conteos) =>
        string.Join(", ", conteos.Where(c => c.Cantidad > 0).Select(c => $"{c.Cantidad} {c.Etiqueta}"));

    private static string NuevoId(string prefijo) => $"{prefijo}-{Guid.NewGuid():N}"[..(prefijo.Length + 13)];

    private static void Reemplazar<T>(List<T> lista, T elemento, Predicate<T> esElMismo)
    {
        var indice = lista.FindIndex(esElMismo);
        if (indice >= 0)
        {
            lista[indice] = elemento;
        }
        else
        {
            lista.Add(elemento);
        }
    }

    private static Lote CrearLote(string id, string unidadId, string nombre, EstadoArea estado, string descripcion, double areaM2,
        params (double Lat, double Lng)[] puntos)
    {
        var poligono = puntos.Select(p => new PuntoGeografico(p.Lat, p.Lng)).ToList();
        return new Lote(id, unidadId, nombre, estado, descripcion, poligono, areaM2, Centro(poligono));
    }

    private static Sublote CrearSublote(string id, string loteId, string nombre, EstadoArea estado, string descripcion, double areaM2,
        params (double Lat, double Lng)[] puntos)
    {
        var poligono = puntos.Select(p => new PuntoGeografico(p.Lat, p.Lng)).ToList();
        return new Sublote(id, loteId, nombre, estado, descripcion, poligono, areaM2, Centro(poligono));
    }

    private static PuntoGeografico Centro(IReadOnlyList<PuntoGeografico> puntos) =>
        new(puntos.Average(p => p.Latitud), puntos.Average(p => p.Longitud));
}
