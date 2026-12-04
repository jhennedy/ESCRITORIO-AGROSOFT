using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Users;

namespace Agrosoft.Infrastructure.Phytosanitary;

/// <summary>
/// Contingencias y tratamientos SIMULADOS en memoria: MOCK_INCIDENCIAS (mock.ts) e INITIAL_TREATMENTS
/// (Tratamientos.tsx, derivados de MOCK_TRATAMIENTOS). Se reemplazará por la API del control fitosanitario.
/// </summary>
public sealed class DemoFitosanitarioService : IFitosanitarioService
{
    private readonly Lock _candado = new();

    private readonly List<Contingencia> _contingencias =
    [
        new("1", "Infestación de áfidos", "1", "Pancoger", "Plaga", "Zona Norte", new DateOnly(2026, 8, 5),
            "Se detectó colonia de áfidos en el envés de las hojas en la hilera 3 y 4.", GravedadContingencia.Alta, EstadoContingencia.Activa,
            "Andrés Torres", 3, "lot-1", "sub-1a", "crop-1"),
        new("2", "Mildiu polvoroso", "2", "Invernadero Principal", "Enfermedad", "Zona Central", new DateOnly(2026, 8, 1),
            "Presencia de mildiu en hojas de pepino. Afectación del 15% del cultivo.", GravedadContingencia.Media, EstadoContingencia.EnSeguimiento,
            "Laura Gómez", 5),
        new("3", "Falla bomba de riego", "3", "Parcela Experimental", "Infraestructura", "Zona Sur", new DateOnly(2026, 7, 28),
            "La bomba de riego principal falló, dejando sin agua 3 camas de cultivo por 6 horas.", GravedadContingencia.Alta, EstadoContingencia.Resuelta,
            "Carlos Mendoza", 2),
        new("4", "Deficiencia de nitrógeno", "5", "Cultivo de Lechuga Sur", "Nutricional", "Zona Sur", new DateOnly(2026, 8, 3),
            "Hojas amarillentas en plantas más antiguas. pH de solución nutritiva fuera de rango.", GravedadContingencia.Media, EstadoContingencia.Activa,
            "Diego Hernández", 4),
        new("5", "Daño por granizo", "4", "Vivero Agrosoft", "Clima", "Zona Este", new DateOnly(2026, 7, 20),
            "Granizo dañó malla de sombrío. Pérdida del 8% de plántulas de tomate.", GravedadContingencia.Baja, EstadoContingencia.Cerrada,
            "Patricia Ruiz", 6),
        new("6", "Gusano cogollero", "1", "Pancoger", "Plaga", "Lote 1", new DateOnly(2026, 9, 20),
            "Daño en cogollos de plantas jóvenes de maíz. Se observan perforaciones en el 10% de las plantas.", GravedadContingencia.Media, EstadoContingencia.Activa,
            "Andrés Ruiz", 2, "lot-1", "sub-1b", "crop-2"),
    ];

    private readonly List<Tratamiento> _tratamientos =
    [
        T("1", "Aplicación de Imidacloprid 70%", "Insecticida", "Fríjol", "Pancoger", "Lote 1", "Sublote 1A", new DateOnly(2026, 8, 6), "Andrés Torres",
            "Imidacloprid 70%", "150 ml/100L", "Aplicación dirigida", "Infestación de áfidos", EstadoTratamiento.EnEjecucion, AprobacionTratamiento.Pendiente, 86400, "crop-1"),
        T("2", "Aplicación de Cobre Oxicloruro 50%", "Fungicida", "Pepino", "Hortalizas", "Lote 3", "Sublote 1B", new DateOnly(2026, 8, 2), "Laura Gómez",
            "Cobre Oxicloruro 50%", "200 g/100L", "Aspersión foliar", "Mildiu polvoroso", EstadoTratamiento.Seguimiento, AprobacionTratamiento.Pendiente, 118400),
        T("3", "Fertilización correctiva", "Fertilización", "Fríjol", "Pancoger", "Lote 1", "Sin sublote", new DateOnly(2026, 7, 25), "Carlos Mendoza",
            "Nitrato de Calcio", "5 kg/1000L", "Aplicación dirigida", "Infestación de áfidos", EstadoTratamiento.EnEjecucion, AprobacionTratamiento.Aprobado, 150400),
        T("4", "Aplicación de Ácido Fosfórico 85%", "Corrección pH", "Lechuga", "Pancoger", "Lote 1", "Sublote 1B", new DateOnly(2026, 8, 4), "Diego Hernández",
            "Ácido Fosfórico 85%", "10 ml/100L", "Aspersión foliar", "Mildiu polvoroso", EstadoTratamiento.Seguimiento, AprobacionTratamiento.Aprobado, 182400),
        T("5", "Aplicación de Trichoderma harzianum", "Preventivo", "Fríjol", "Pancoger", "Lote 1", "Sin sublote", new DateOnly(2026, 7, 15), "Patricia Ruiz",
            "Trichoderma harzianum", "2 kg/ha", "Aplicación dirigida", "Infestación de áfidos", EstadoTratamiento.Finalizado, AprobacionTratamiento.Aprobado, 214400),
        T("6", "Aplicación de Spinosad 12%", "Insecticida", "Maíz", "Pancoger", "Lote 1", "Sublote 1B", new DateOnly(2026, 9, 21), "Andrés Ruiz",
            "Spinosad 12%", "80 ml/100L", "Aspersión foliar", "Mildiu polvoroso", EstadoTratamiento.EnEjecucion, AprobacionTratamiento.Aprobado, 246400, "crop-2"),
    ];

    public Task<IReadOnlyList<Contingencia>> ObtenerContingenciasAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Contingencia>>(_contingencias.ToList());
        }
    }

    public Task<Contingencia> GuardarContingenciaAsync(Contingencia contingencia, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contingencia);
        lock (_candado)
        {
            return Task.FromResult(Guardar(_contingencias, contingencia, c => c.Id, c => c with { Id = $"inc-{Guid.NewGuid():N}"[..12] }));
        }
    }

    public Task EliminarContingenciaAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            _contingencias.RemoveAll(c => c.Id == id);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Tratamiento>> ObtenerTratamientosAsync(CancellationToken cancellationToken = default)
    {
        lock (_candado)
        {
            return Task.FromResult<IReadOnlyList<Tratamiento>>(_tratamientos.ToList());
        }
    }

    public Task<Tratamiento> GuardarTratamientoAsync(Tratamiento tratamiento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tratamiento);
        lock (_candado)
        {
            return Task.FromResult(Guardar(_tratamientos, tratamiento, t => t.Id, t => t with { Id = $"treatment-{Guid.NewGuid():N}"[..18] }));
        }
    }

    public Task<OpcionesFitosanitario> ObtenerOpcionesAsync(string? cultivoId, CancellationToken cancellationToken = default) =>
        Task.FromResult(OpcionesFitosanitario.Prototipo);

    /// <summary>Actualiza el registro con el mismo Id o inserta el nuevo al principio.</summary>
    private static T Guardar<T>(List<T> lista, T registro, Func<T, string> id, Func<T, T> conNuevoId)
    {
        var indice = lista.FindIndex(r => id(r) == id(registro));
        if (indice >= 0)
        {
            lista[indice] = registro;
            return registro;
        }

        if (string.IsNullOrEmpty(id(registro)))
        {
            registro = conNuevoId(registro);
        }

        lista.Insert(0, registro);
        return registro;
    }

    private static Tratamiento T(
        string id, string nombre, string tipo, string cultivo, string unidad, string lote, string sublote, DateOnly fecha, string responsable,
        string producto, string dosis, string metodo, string origen, EstadoTratamiento estado, AprobacionTratamiento aprobacion, decimal costo,
        string? cultivoId = null) =>
        new(id, nombre, tipo, cultivo, unidad, lote, sublote, fecha, responsable, producto, dosis, metodo, origen, estado, aprobacion, costo,
            string.Empty, Rol.Tecnico, CultivoId: cultivoId);
}
