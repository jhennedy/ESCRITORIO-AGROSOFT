using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Reservas y catálogos del inventario contra la API NestJS.
/// </summary>
/// <remarks>
/// <para><b>Reservas.</b> En el backend las reservas reales (las que descuentan el disponible) son las de cada actividad:
/// POST /actividades las crea y suma <c>stockReservado</c>; POST /actividades/:id/completar descuenta lo usado y las
/// libera. Por eso aquí solo se leen (actividades pendientes o en curso) y <see cref="ReservarAsync"/>,
/// <see cref="LiberarActividadAsync"/> y <see cref="CambiarEstadoActividadAsync"/> no envían nada: lo hace el backend
/// dentro de la operación de la actividad. El recurso independiente /reservas no se usa porque no afecta el stock.</para>
/// <para><b>Catálogos.</b> Categorías, proveedores y almacenes con CRUD real. Guardar el catálogo sincroniza la lista
/// completa: crea las entradas nuevas, actualiza las modificadas y elimina las que ya no están.</para>
/// </remarks>
public sealed class ApiReservasInventarioService(IApiClient api) : IReservasInventarioService
{
    private static readonly string[] EstadosCerrados = ["completada", "cancelada", "finalizada"];

    public async Task<IReadOnlyList<ReservaInsumo>> ObtenerReservasInsumosAsync(CancellationToken cancellationToken = default)
    {
        var contexto = await CargarContextoAsync(cancellationToken);
        var filas = new List<ReservaInsumo>();
        foreach (var actividad in contexto.Actividades)
        {
            var reservas = await api.GetAsync<List<ReservaActividadDto>>(ApiEndpoints.ReservasDeActividad(actividad.Id!), cancellationToken);

            // Se filtra por actividad aunque la ruta ya sea de una actividad: hoy el backend devuelve todas las reservas.
            foreach (var reserva in reservas.Where(r => r.ActividadId == actividad.Id && r.CantidadReservada is > 0))
            {
                var insumo = contexto.Insumos.FirstOrDefault(i => i.Id == reserva.InsumoId);
                var cantidad = reserva.CantidadReservada ?? 0;
                filas.Add(new ReservaInsumo(
                    insumo?.Nombre ?? $"Insumo {reserva.InsumoId}",
                    cantidad,
                    insumo?.StockUso ?? 0,
                    insumo?.UnidadUso ?? string.Empty,
                    contexto.Catalogos.NombreAlmacen(insumo?.AlmacenId),
                    actividad.Nombre ?? string.Empty,
                    await ResponsableAsync(actividad.Id!, cancellationToken),
                    InsumoMapper.Fecha(actividad.Fecha) ?? DateOnly.MinValue,
                    EstadoReserva(actividad.Estado),
                    Math.Round((decimal)cantidad * (insumo?.PrecioUnitarioUso ?? 0), 2),
                    actividad.Id,
                    reserva.InsumoId));
            }
        }

        return filas;
    }

    public async Task<IReadOnlyList<ReservaHerramienta>> ObtenerReservasHerramientasAsync(CancellationToken cancellationToken = default)
    {
        var contexto = await CargarContextoAsync(cancellationToken);
        var filas = new List<ReservaHerramienta>();
        foreach (var actividad in contexto.Actividades)
        {
            var asignadas = await api.GetAsync<List<HerramientaActividadDto>>(ApiEndpoints.HerramientasDeActividad(actividad.Id!), cancellationToken);
            foreach (var grupo in asignadas.Where(h => h.ActividadId == actividad.Id).GroupBy(h => h.ActivoFijoId))
            {
                var herramienta = contexto.Insumos.FirstOrDefault(i => i.Id == grupo.Key);
                filas.Add(new ReservaHerramienta(
                    herramienta?.Nombre ?? $"Herramienta {grupo.Key}",
                    grupo.Count(),
                    (int)Math.Max(grupo.Count(), herramienta?.StockPresentacion ?? 0),
                    grupo.Sum(h => h.HorasEstimadas ?? 0),
                    contexto.Catalogos.NombreAlmacen(herramienta?.AlmacenId),
                    actividad.Nombre ?? string.Empty,
                    await ResponsableAsync(actividad.Id!, cancellationToken),
                    InsumoMapper.Fecha(actividad.Fecha) ?? DateOnly.MinValue,
                    EstadoReserva(actividad.Estado),
                    actividad.Id));
            }
        }

        return filas;
    }

    /// <summary>Sin llamada: el backend reserva al crear la actividad (POST /actividades con sus insumos y herramientas).</summary>
    public Task ReservarAsync(IEnumerable<ReservaInsumo> insumos, IEnumerable<ReservaHerramienta> herramientas, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    /// <summary>Sin llamada: el backend libera al completar la actividad (POST /actividades/:id/completar).</summary>
    public Task LiberarActividadAsync(string actividadId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Sin llamada: el estado de la reserva es el de la actividad.</summary>
    public Task CambiarEstadoActividadAsync(string actividadId, string estado, CancellationToken cancellationToken = default) => Task.CompletedTask;

    // ── Catálogos ──

    public async Task<IReadOnlyList<EntradaCatalogo>> ObtenerCatalogoAsync(TipoCatalogo tipo, CancellationToken cancellationToken = default) =>
        tipo switch
        {
            TipoCatalogo.Categoria => (await api.GetAsync<List<CategoriaApiDto>>(ApiEndpoints.Categorias, cancellationToken))
                .Where(c => !string.IsNullOrEmpty(c.Id))
                .Select(c => new EntradaCatalogo(c.Nombre ?? string.Empty, TipoCategoria(c.Tipo), c.Descripcion ?? string.Empty, c.Id))
                .ToList(),
            TipoCatalogo.Proveedor => (await api.GetAsync<List<ProveedorApiDto>>(ApiEndpoints.Proveedores, cancellationToken))
                .Where(p => !string.IsNullOrEmpty(p.Id))
                .Select(p => new EntradaCatalogo(p.Nombre ?? string.Empty, string.Empty, string.Empty, p.Id))
                .ToList(),
            _ => (await api.GetAsync<List<AlmacenApiDto>>(ApiEndpoints.Almacenes, cancellationToken))
                .Where(a => !string.IsNullOrEmpty(a.Id))
                .Select(a => new EntradaCatalogo(a.Nombre ?? string.Empty, a.Ubicacion ?? string.Empty, a.Descripcion ?? string.Empty, a.Id))
                .ToList(),
        };

    public async Task<IReadOnlyList<EntradaCatalogo>> GuardarCatalogoAsync(TipoCatalogo tipo, IReadOnlyList<EntradaCatalogo> entradas, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        var actuales = await ObtenerCatalogoAsync(tipo, cancellationToken);

        foreach (var entrada in entradas)
        {
            var anterior = entrada.Id is null ? null : actuales.FirstOrDefault(a => a.Id == entrada.Id);
            if (entrada.Id is null)
            {
                await api.EnviarAsync(HttpMethod.Post, Ruta(tipo, null), Cuerpo(tipo, entrada), cancellationToken);
            }
            else if (anterior is not null && anterior with { Id = null } != entrada with { Id = null })
            {
                var metodo = tipo == TipoCatalogo.Almacen ? HttpMethod.Put : HttpMethod.Patch;
                await api.EnviarAsync(metodo, Ruta(tipo, entrada.Id), Cuerpo(tipo, entrada), cancellationToken);
            }
        }

        var conservadas = entradas.Where(e => e.Id is not null).Select(e => e.Id).ToHashSet();
        foreach (var eliminada in actuales.Where(a => !conservadas.Contains(a.Id)))
        {
            await api.EnviarAsync(HttpMethod.Delete, Ruta(tipo, eliminada.Id), cancellationToken: cancellationToken);
        }

        return await ObtenerCatalogoAsync(tipo, cancellationToken);
    }

    // ── Auxiliares ──

    private sealed record Contexto(IReadOnlyList<ActividadResumenDto> Actividades, IReadOnlyList<InsumoApiDto> Insumos, CatalogosApi Catalogos);

    private readonly Dictionary<string, string> _responsables = [];

    private async Task<Contexto> CargarContextoAsync(CancellationToken cancellationToken)
    {
        _responsables.Clear();
        var actividades = api.GetAsync<List<ActividadResumenDto>>(ApiEndpoints.Actividades, cancellationToken);
        var insumos = api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken);
        var catalogos = CatalogosApi.CargarAsync(api, cancellationToken);
        await Task.WhenAll(actividades, insumos, catalogos);

        var abiertas = actividades.Result
            .Where(a => !string.IsNullOrEmpty(a.Id) && !EstadosCerrados.Contains((a.Estado ?? string.Empty).Trim().ToLowerInvariant()))
            .ToList();
        return new Contexto(abiertas, insumos.Result, catalogos.Result);
    }

    private async Task<string> ResponsableAsync(string actividadId, CancellationToken cancellationToken)
    {
        if (!_responsables.TryGetValue(actividadId, out var nombre))
        {
            var responsables = await api.GetAsync<List<ResponsableActividadDto>>(ApiEndpoints.ResponsablesDeActividad(actividadId), cancellationToken);
            nombre = string.Join(", ", responsables
                .Where(r => r.ActividadId == actividadId && !string.IsNullOrWhiteSpace(r.Nombre))
                .Select(r => r.Nombre!.Trim()));
            _responsables[actividadId] = nombre;
        }

        return nombre;
    }

    /// <summary>Una actividad en curso tiene sus insumos «En uso»; una pendiente, «Reservado».</summary>
    internal static string EstadoReserva(string? estadoActividad) =>
        (estadoActividad ?? string.Empty).Trim().ToLowerInvariant() is "en_proceso" or "en_curso" or "en proceso" or "en curso"
            ? "En uso"
            : "Reservado";

    private static string TipoCategoria(string? tipo) =>
        string.Equals(tipo, "Herramienta", StringComparison.OrdinalIgnoreCase) ? "Herramienta" : "Insumo";

    private static string Ruta(TipoCatalogo tipo, string? id) => (tipo, id) switch
    {
        (TipoCatalogo.Categoria, null) => ApiEndpoints.Categorias,
        (TipoCatalogo.Categoria, { } i) => ApiEndpoints.Categoria(i),
        (TipoCatalogo.Proveedor, null) => ApiEndpoints.Proveedores,
        (TipoCatalogo.Proveedor, { } i) => ApiEndpoints.Proveedor(i),
        (_, null) => ApiEndpoints.Almacenes,
        (_, { } i) => ApiEndpoints.Almacen(i),
    };

    private static object Cuerpo(TipoCatalogo tipo, EntradaCatalogo entrada)
    {
        var nombre = entrada.Nombre.Trim();
        if (nombre.Length == 0)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("El nombre es obligatorio."));
        }

        return tipo switch
        {
            TipoCatalogo.Categoria => new GuardarCategoriaRequestDto(nombre, entrada.Descripcion.Trim(), TipoCategoria(entrada.Detalle)),
            TipoCatalogo.Proveedor => new GuardarProveedorRequestDto(nombre),
            _ => new GuardarAlmacenRequestDto(
                nombre,
                entrada.Descripcion.Trim(),
                string.IsNullOrWhiteSpace(entrada.Detalle)
                    ? throw new ServicioDatosException(ErroresDatos.Invalido("La ubicación del almacén es obligatoria."))
                    : entrada.Detalle.Trim()),
        };
    }
}
