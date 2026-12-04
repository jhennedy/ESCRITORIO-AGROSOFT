using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Finance;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Finance;

/// <summary>
/// Transacciones financieras y metas de producción contra la API NestJS.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/finanzas.md. Como en el prototipo, las ventas, compras y actividades aparecen solas como
/// transacciones automáticas: antes de listar se llama a POST /transacciones-financieras/generar, que solo agrega las que
/// faltan. Si el rol no puede crear transacciones, se lista lo que ya existe.</para>
/// <para>La transacción manual se relaciona por id con la actividad, el insumo o la venta elegidos en el formulario.</para>
/// <para>El avance de cada meta lo calcula el servidor con las ventas no anuladas de la unidad.</para>
/// </remarks>
public sealed class ApiFinanzasService(IApiClient api) : IFinanzasService
{
    private static readonly string[] Meses = ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    public async Task<IReadOnlyList<TransaccionFinanciera>> ObtenerTransaccionesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await api.EnviarAsync(HttpMethod.Post, ApiEndpoints.GenerarTransacciones, cancellationToken: cancellationToken);
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            // Sin finanzas.crear: se muestran las transacciones ya generadas.
        }

        var transacciones = api.GetAsync<List<TransaccionApiDto>>(ApiEndpoints.Transacciones, cancellationToken);
        var insumos = OpcionalAsync(() => api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken));
        await Task.WhenAll(transacciones, insumos);
        var nombresInsumos = (insumos.Result ?? []).Where(i => i.Id is not null).ToDictionary(i => i.Id!, i => i.Nombre ?? string.Empty);
        return transacciones.Result
            .Where(t => !string.IsNullOrEmpty(t.Id))
            .OrderByDescending(t => t.Fecha)
            .Select(t => Mapear(t, nombresInsumos))
            .ToList();
    }

    public async Task<TransaccionFinanciera> RegistrarTransaccionAsync(TransaccionFinanciera transaccion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        var relacion = transaccion.Relacionado.Trim();
        int? actividadId = null, insumoId = null, ventaId = null;
        if (relacion.StartsWith("ACT-", StringComparison.OrdinalIgnoreCase))
        {
            actividadId = LeerNumero(relacion[4..].Split(' ')[0]);
        }
        else if (relacion.StartsWith("AGS-", StringComparison.OrdinalIgnoreCase))
        {
            ventaId = LeerNumero(relacion[4..]); // la factura AGS-000128 es la venta 128
        }
        else if (relacion is { Length: > 0 } and not "—")
        {
            var insumos = await api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken);
            insumoId = LeerNumero(insumos.FirstOrDefault(i => string.Equals(i.Nombre?.Trim(), relacion, StringComparison.OrdinalIgnoreCase))?.Id);
        }

        var dto = await api.PostAsync<TransaccionApiDto>(
            ApiEndpoints.Transacciones,
            new CrearTransaccionRequestDto(
                transaccion.Tipo == TipoTransaccion.Ingreso ? "ingreso" : "egreso",
                transaccion.Categoria,
                transaccion.Monto,
                string.IsNullOrWhiteSpace(transaccion.Descripcion) ? null : transaccion.Descripcion.Trim(),
                new DateTimeOffset(transaccion.FechaHora).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
                actividadId,
                insumoId,
                ventaId),
            cancellationToken);
        return Mapear(dto, new Dictionary<string, string>()) with { Relacionado = relacion.Length > 0 ? relacion : "—" };
    }

    public async Task<IReadOnlyList<MetaProduccion>> ObtenerMetasAsync(CancellationToken cancellationToken = default)
    {
        var metas = api.GetAsync<List<MetaApiDto>>(ApiEndpoints.MetasProduccion, cancellationToken);
        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        await Task.WhenAll(metas, unidades);
        return metas.Result
            .Where(m => !string.IsNullOrEmpty(m.Id))
            .Select(m => MapearMeta(m, unidades.Result))
            .ToList();
    }

    public async Task GuardarMetaAsync(MetaProduccion meta, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meta);
        var unidades = await api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        var unidadId = LeerNumero(unidades.FirstOrDefault(u => string.Equals(u.Nombre?.Trim(), meta.UnidadProductiva.Trim(), StringComparison.OrdinalIgnoreCase))?.Id)
            ?? throw new ServicioDatosException(ErroresDatos.Invalido($"La unidad productiva «{meta.UnidadProductiva}» no existe."));
        await api.PostAsync<MetaApiDto>(
            ApiEndpoints.MetasProduccion,
            new DefinirMetaRequestDto(unidadId, meta.Anio, meta.MetaAnual),
            cancellationToken);
    }

    public async Task<OpcionesFinanzas> ObtenerOpcionesAsync(CancellationToken cancellationToken = default)
    {
        var actividades = OpcionalAsync(() => api.GetAsync<List<ActividadApiDto>>(ApiEndpoints.Actividades, cancellationToken));
        var insumos = OpcionalAsync(() => api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken));
        var ventas = OpcionalAsync(() => api.GetAsync<List<VentaApiDto>>(ApiEndpoints.Ventas, cancellationToken));
        var unidades = OpcionalAsync(() => api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken));
        await Task.WhenAll(actividades, insumos, ventas, unidades);

        return new OpcionesFinanzas(
            [OpcionesFinanzas.Ninguna, .. (actividades.Result ?? [])
                .Where(a => LeerNumero(a.Id) is not null)
                .OrderByDescending(a => LeerNumero(a.Id))
                .Select(a => $"ACT-{LeerNumero(a.Id):D6} · {a.Nombre}")],
            [OpcionesFinanzas.Ninguno, .. (insumos.Result ?? []).Select(i => i.Nombre ?? string.Empty).Where(n => n.Length > 0).Distinct()],
            [OpcionesFinanzas.Ninguna, .. (ventas.Result ?? [])
                .Where(v => v.Estado != "anulada" && LeerNumero(v.Id) is not null)
                .OrderByDescending(v => LeerNumero(v.Id))
                .Select(v => v.Factura is { Numero: { } n } f ? $"{f.Prefijo ?? "AGS"}-{n}" : $"AGS-{LeerNumero(v.Id):D6}")],
            (unidades.Result ?? []).Select(u => u.Nombre ?? string.Empty).Where(n => n.Length > 0).ToList());
    }

    // ── Mapeos (internos para las pruebas) ──

    internal static TransaccionFinanciera Mapear(TransaccionApiDto dto, IReadOnlyDictionary<string, string> insumos)
    {
        var relacionado = !string.IsNullOrWhiteSpace(dto.Referencia) ? dto.Referencia
            : dto.ActividadId is { } a && LeerNumero(a) is { } actividad ? $"ACT-{actividad:D6}"
            : dto.VentaId is { } v && LeerNumero(v) is { } venta ? $"AGS-{venta:D6}"
            : dto.InsumoId is { } i ? insumos.TryGetValue(i, out var nombre) ? nombre : $"INV-{i}"
            : "—";
        return new TransaccionFinanciera(
            dto.Id ?? string.Empty,
            (dto.Fecha ?? DateTimeOffset.Now).ToLocalTime().DateTime,
            dto.Tipo == "ingreso" ? TipoTransaccion.Ingreso : TipoTransaccion.Egreso,
            dto.Categoria ?? string.Empty,
            dto.Descripcion is { Length: > 0 } d ? d : dto.Categoria ?? string.Empty,
            dto.Monto ?? 0,
            dto.Origen ?? "manual",
            relacionado,
            dto.Usuario ?? string.Empty);
    }

    internal static MetaProduccion MapearMeta(MetaApiDto dto, IReadOnlyList<UnidadProductivaDto> unidades) => new(
        dto.Id ?? string.Empty,
        unidades.FirstOrDefault(u => u.Id == dto.UnidadProductivaId)?.Nombre ?? string.Empty,
        dto.Anio ?? 0,
        dto.MetaAnual ?? 0,
        dto.EsperadoFecha ?? 0,
        (dto.VentasMensuales ?? [])
            .Where(v => v.Mes is >= 1 and <= 12)
            .Select(v => new VentaMensual(Meses[v.Mes - 1], v.Ventas ?? 0, v.Acumulado ?? 0, v.Avance ?? 0))
            .ToList());

    private static async Task<List<T>?> OpcionalAsync<T>(Func<Task<List<T>>> consulta)
    {
        try
        {
            return await consulta();
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return null;
        }
    }

    private static int? LeerNumero(string? texto) =>
        int.TryParse(texto?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
