using Agrosoft.Core.Activities;

namespace Agrosoft.Infrastructure.Activities;

/// <summary>
/// Actividades SIMULADAS en memoria con MOCK_ACTIVIDADES (mock.ts), ACTIVITY_META, ACTIVITY_DETAIL_META y los recursos
/// reservables de activityReservations.ts. Se reemplazará por la API de actividades.
/// Las reservas hechas al programar una actividad descuentan el disponible hasta que la actividad se completa.
/// </summary>
public sealed class DemoActividadesService : IActividadesService
{
    private readonly Lock _candado = new();
    private readonly List<Actividad> _actividades;
    private readonly Dictionary<string, DetalleActividad> _detalles;

    /// <summary>Actividades cuyas reservas descuentan el disponible (programadas aquí y aún sin completar).</summary>
    private readonly HashSet<string> _conReserva = [];

    private static readonly IReadOnlyList<InsumoReservable> Insumos =
    [
        new("in-1", "Fungicida cúprico", "g", "Bodega principal", 18000, 15500, 42.5m),
        new("in-2", "Abono orgánico compostado", "g", "Bodega principal", 1200000, 1050000, .76m),
        new("in-3", "Herbicida orgánico", "ml", "Cuarto frío", 160000, 140000, 6.3m),
        new("in-4", "Semilla de frijol cargamento", "g", "Cuarto frío", 15000, 10000, 17.2m),
        new("in-5", "Insecticida biológico", "ml", "Cuarto frío", 2000, 0, 74.5m),
    ];

    private static readonly IReadOnlyList<HerramientaReservable> Herramientas =
    [
        new("he-1", "Guadaña a gasolina", 1, 1, "Maquinaria", "Taller"),
        new("he-2", "Bomba de espalda 20 L", 2, 1, "Herramienta de aplicación", "Taller"),
        new("he-3", "Tijeras de poda profesional", 6, 5, "Herramienta manual", "Bodega principal"),
        new("he-4", "Pala punta redonda", 10, 6, "Herramienta manual", "Taller"),
    ];

    public DemoActividadesService()
    {
        _actividades =
        [
            new("1", "Deshierba y aporque", "1", "Pancoger", "Lote 1", "Fríjol", "Mantenimiento", "Deshierba", new DateOnly(2026, 8, 9), new TimeOnly(7, 0),
                "Andrés Torres", "Deshierba y aporque en las hileras de fríjol para favorecer el desarrollo radicular.",
                ["Desinfectante Tego 51"], ["Tijeras de poda", "Guantes"], 4, EstadoActividad.Completada, 118400, "lot-1", "sub-1a", "crop-1"),
            new("2", "Transplante de plántulas", "2", "Hortalizas", "Lote 3", "Pepino", "Siembra", "Trasplante", new DateOnly(2026, 8, 8), new TimeOnly(6, 30),
                "Laura Gómez", "Trasplante de 400 plántulas de pepino desde el vivero al invernadero. Distancia 40x60 cm.",
                ["Sustrato", "Fungicida preventivo"], ["Bandejas", "Regadera"], 6, EstadoActividad.Completada, 286000),
            new("3", "Monitoreo de plagas", "1", "Pancoger", "Lote 1", "Fríjol", "Monitoreo", "Control fitosanitario", new DateOnly(2026, 8, 10), new TimeOnly(8, 0),
                "Diego Hernández", "Revisión semanal de trampas amarillas y conteo de insectos plaga en parcelas 1 a 5.",
                ["Trampas amarillas"], ["Lupa de campo", "Libreta"], 2, EstadoActividad.EnProgreso, 74200, "lot-1", "sub-1a", "crop-1"),
            new("4", "Fertirrigación NPK", "5", "Hortalizas", "Lote 2", "Lechuga", "Fertilización", "Fertirrigación", new DateOnly(2026, 8, 10), new TimeOnly(6, 0),
                "Diego Hernández", "Preparación y aplicación de solución nutritiva completa con NPK 20-20-20.",
                ["NPK 20-20-20", "Microelementos"], ["Bomba dosificadora", "pH-metro"], 1, EstadoActividad.EnProgreso, 193500),
            new("5", "Siembra de semillas", "4", "Vivero", "Lote de propagación", "Tomate cherry", "Siembra", "Semillero", new DateOnly(2026, 8, 7), new TimeOnly(7, 30),
                "Patricia Ruiz", "Siembra de 2000 semillas de tomate cherry en bandejas de germinación con sustrato Sunshine.",
                ["Semillas tomate cherry", "Sustrato Sunshine"], ["Bandejas 128 alveolos", "Regadera"], 3, EstadoActividad.Completada, 342800),
            new("6", "Siembra de maíz", "1", "Pancoger", "Lote 1", "Maíz", "Siembra", "Siembra directa", new DateOnly(2026, 9, 15), new TimeOnly(6, 30),
                "Andrés Ruiz", "Siembra de maíz amarillo a 80 x 25 cm, dos semillas por sitio.",
                ["Semillas de maíz"], ["Azadón"], 2, EstadoActividad.Completada, 96000, "lot-1", "sub-1b", "crop-2"),
            new("7", "Fertilización de maíz", "1", "Pancoger", "Lote 1", "Maíz", "Fertilización", "Fertilización de cobertura", new DateOnly(2026, 10, 2), new TimeOnly(7, 0),
                "Andrés Ruiz", "Aplicación de fertilizante nitrogenado a los 15 días después de la siembra.",
                ["NPK 20-20-20"], ["Bomba dosificadora"], 1, EstadoActividad.Pendiente, 138000, "lot-1", "sub-1b", "crop-2"),
        ];

        _detalles = new Dictionary<string, DetalleActividad>
        {
            ["1"] = Detalle(_actividades[0], 6.5, 180, 8500, "Poda terminada y plantas verificadas",
                [new("Andrés Torres", 4.5, 8500, "Responsable principal"), new("Laura Gómez", 2, 8500, "Personal de apoyo")],
                new(55250, 37150, 16000, 10000),
                [(2, 2, "L", 18575)],
                [new("Tijeras de poda", "Herramienta de corte", 4.5, 1200, 1, "Taller"), new("Guantes", "Herramienta", 4.5, 1022.22m, 1, "Taller")],
                new("Recolección de residuos de poda", "Servicios Agrícolas del Huila", 2, 8000),
                "Estado de las plantas antes de la poda", "Resultado de la poda de formación"),
            ["2"] = Detalle(_actividades[1], 8, 400, 9200, "Trasplante completado en el área programada",
                [new("Laura Gómez", 4, 9200, "Responsable principal"), new("Patricia Ruiz", 2, 9200, "Personal de apoyo"), new("Diego Hernández", 2, 9200, "Personal de apoyo")],
                new(73600, 148400, 48000, 16000),
                [(6, 5.5, "bultos", 22000), (1, .5, "L", 54800)],
                [new("Bandejas", "Herramienta", 6, 1600, 1, "Taller"), new("Regadera", "Herramienta", 4, 1600, 1, "Taller")],
                new("Preparación mecanizada del terreno", "Servicios Agrícolas del Huila", 3, 16000),
                "Camas preparadas antes del trasplante", "Plántulas establecidas en el invernadero"),
            ["3"] = Detalle(_actividades[2], 4, 250, 8000, "Monitoreo aún en ejecución",
                [new("Diego Hernández", 2.5, 8000, "Responsable principal"), new("Andrés Torres", 1.5, 8000, "Personal de apoyo")],
                new(32000, 15200, 15000, 12000),
                [(10, 8, "und", 1900)],
                [new("Lupa de campo", "Instrumento de medición", 2.5, 2800, 1, "Taller"), new("Libreta", "Herramienta", 4, 1250, 1, "Taller")],
                new("Diagnóstico fitosanitario", "Laboratorio Agrosoft", 1.5, 10000),
                "Trampas revisadas al iniciar el monitoreo", "Hallazgos registrados durante el recorrido"),
            ["4"] = Detalle(_actividades[3], 5.5, 320, 8800, "Aplicación iniciada según programación",
                [new("Diego Hernández", 3.5, 8800, "Responsable principal"), new("Laura Gómez", 2, 8800, "Personal de apoyo")],
                new(48400, 101100, 28000, 16000),
                [(4, 3.5, "kg", 24900), (.5, .4, "kg", 34875)],
                [new("Bomba dosificadora", "Herramienta motorizada", 4, 3000, 1, "Taller"), new("pH-metro", "Instrumento de medición", 2, 2000, 1, "Taller")],
                new("Calibración del sistema de fertirriego", "Riegos del Huila", 2, 14000),
                "Preparación de la solución nutritiva", "Aplicación por el sistema de fertirriego"),
            ["5"] = Detalle(_actividades[4], 7, 2000, 8200, "Siembra y conteo de bandejas finalizados",
                [new("Patricia Ruiz", 4, 8200, "Responsable principal"), new("Andrés Torres", 3, 8200, "Personal de apoyo")],
                new(57400, 221400, 48000, 16000),
                [(2, 2, "sobres", 65400), (5, 4.2, "bultos", 21571.43m)],
                [new("Bandejas 128 alveolos", "Herramienta", 5, 2000, 1, "Taller"), new("Regadera", "Herramienta", 3, 2000, 1, "Taller")],
                new("Desinfección del área de propagación", "Servicios Vivero Seguro", 3, 16000),
                "Bandejas y sustrato antes de la siembra", "Bandejas sembradas e identificadas"),
        };
    }

    private static DetalleActividad Detalle(
        Actividad actividad, double horas, int plantas, decimal tarifa, string motivo, IReadOnlyList<ResponsableActividad> responsables, CostosActividad costos,
        IReadOnlyList<(double Reservado, double Usado, string Unidad, decimal CostoUnitario)> insumos, IReadOnlyList<HerramientaActividad> herramientas,
        ServicioActividad servicio, string antes, string despues) =>
        new(horas, plantas, tarifa, motivo, responsables, costos,
            actividad.Insumos.Select((nombre, i) => i < insumos.Count
                ? new InsumoActividad(nombre, insumos[i].Reservado, insumos[i].Usado, insumos[i].Unidad, insumos[i].CostoUnitario, "Bodega principal", Math.Max(0, 12 - insumos[i].Reservado))
                : new InsumoActividad(nombre, 0, 0, "kg", 0, "Bodega principal", 12)).ToList(),
            herramientas, [servicio], antes, despues, []);

    public Task<IReadOnlyList<Actividad>> ObtenerActividadesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Actividad>>(_actividades.ToList());
        }
    }

    public Task<Actividad?> ObtenerActividadAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult(_actividades.FirstOrDefault(a => a.Id == id));
        }
    }

    public Task<DetalleActividad> ObtenerDetalleAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            if (_detalles.TryGetValue(id, out var detalle))
            {
                return Task.FromResult(detalle);
            }

            var responsable = _actividades.FirstOrDefault(a => a.Id == id)?.Responsable ?? "Sin asignar";
            return Task.FromResult(DetalleActividad.Vacio(responsable));
        }
    }

    public Task<Actividad> RegistrarAsync(Actividad actividad, DetalleActividad detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        ArgumentNullException.ThrowIfNull(detalle);
        lock (_candado)
        {
            if (string.IsNullOrEmpty(actividad.Id))
            {
                actividad = actividad with { Id = $"custom-{Guid.NewGuid():N}"[..15] };
            }

            _actividades.Add(actividad);
            _detalles[actividad.Id] = detalle;
            if (actividad.Estado != EstadoActividad.Completada)
            {
                _conReserva.Add(actividad.Id);
            }

            return Task.FromResult(actividad);
        }
    }

    public Task GuardarActividadAsync(Actividad actividad, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        lock (_candado)
        {
            var indice = _actividades.FindIndex(a => a.Id == actividad.Id);
            if (indice >= 0)
            {
                _actividades[indice] = actividad;
            }
        }

        return Task.CompletedTask;
    }

    public Task GuardarDetalleAsync(string id, DetalleActividad detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        lock (_candado)
        {
            _detalles[id] = detalle;
        }

        return Task.CompletedTask;
    }

    public Task CambiarEstadoAsync(string id, EstadoActividad estado, string motivo, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var indice = _actividades.FindIndex(a => a.Id == id);
            if (indice < 0)
            {
                return Task.CompletedTask;
            }

            _actividades[indice] = _actividades[indice] with { Estado = estado };
            var detalle = _detalles.TryGetValue(id, out var d) ? d : DetalleActividad.Vacio(_actividades[indice].Responsable);
            _detalles[id] = detalle with { MotivoCambio = string.IsNullOrWhiteSpace(motivo) ? detalle.MotivoCambio : motivo.Trim() };
            if (estado == EstadoActividad.Completada)
            {
                _conReserva.Remove(id);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<InsumoReservable>> ObtenerInsumosReservablesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var reservados = _conReserva.SelectMany(id => _detalles[id].Insumos).ToList();
            return Task.FromResult<IReadOnlyList<InsumoReservable>>(Insumos
                .Select(i => i with { Disponible = Math.Max(0, i.Disponible - reservados.Where(r => r.Nombre == i.Nombre).Sum(r => r.Reservado)) })
                .ToList());
        }
    }

    public Task<IReadOnlyList<HerramientaReservable>> ObtenerHerramientasReservablesAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            var ocupadas = _conReserva.SelectMany(id => _detalles[id].Herramientas).ToList();
            return Task.FromResult<IReadOnlyList<HerramientaReservable>>(Herramientas
                .Select(h => h with { Disponible = Math.Max(0, h.Disponible - ocupadas.Where(o => o.Nombre == h.Nombre).Sum(o => o.Unidades)) })
                .ToList());
        }
    }

    public Task<OpcionesActividad> ObtenerOpcionesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(OpcionesActividad.Prototipo);

    /// <summary>En el prototipo la evidencia solo es el nombre del archivo, que el detalle guarda con GuardarDetalleAsync.</summary>
    public Task AgregarEvidenciaAsync(string id, string rutaImagen, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
