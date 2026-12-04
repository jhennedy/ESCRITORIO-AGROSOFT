using System.Collections.Concurrent;
using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Production;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Production;

/// <summary>
/// Cosechas contra la API NestJS: cada cosecha es un lote de producción (kg) que luego se vende en Ventas.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/produccion.md. El backend calcula el stock disponible y el costo (lo acumulado por el
/// cultivo que aún no se repartió) y registra el movimiento de entrada.</para>
/// <para>El nombre que se escribe en «Cultivo» es el producto del catálogo: si no existe, se crea con unidad kg.</para>
/// <para>La unidad de la cosecha se guarda en <c>unidadMedida</c> (PR1). Las toneladas se envían convertidas a kg y se
/// muestran en toneladas. «Unidades» y «cajas» no se pueden convertir: <c>cantidadKg</c> lleva esa misma cantidad, así que
/// su stock y sus ventas se cuentan en esa unidad (la web, que no conoce la columna, las muestra como kg).</para>
/// <para>Cambiar el producto de una cosecha ya registrada no se guarda (pendiente PR2): se conserva en memoria.</para>
/// </remarks>
public sealed class ApiCosechasService(IApiClient api) : ICosechasService
{
    internal const string Kg = "kg";
    internal const string Toneladas = "toneladas";

    /// <summary>PR2: nombre de producto cambiado al editar (id → nombre).</summary>
    private readonly ConcurrentDictionary<string, string> _nombres = new();

    public async Task<IReadOnlyList<Cosecha>> ObtenerCosechasAsync(CancellationToken cancellationToken = default)
    {
        var lotesProduccion = api.GetAsync<List<LoteProduccionApiDto>>(ApiEndpoints.LotesProduccion, cancellationToken);
        var productos = api.GetAsync<List<ProductoAgroApiDto>>(ApiEndpoints.ProductosAgro, cancellationToken);
        var cultivos = api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        await Task.WhenAll(lotesProduccion, productos, cultivos, lotes, unidades);

        var contexto = new Catalogos(productos.Result, cultivos.Result, lotes.Result, unidades.Result);
        return lotesProduccion.Result
            .Where(l => !string.IsNullOrEmpty(l.Id))
            .OrderByDescending(l => l.FechaCosecha)
            .ThenByDescending(l => LeerId(l.Id))
            .Select(l => Mapear(l, contexto))
            .ToList();
    }

    public async Task<Cosecha> GuardarCosechaAsync(Cosecha cosecha, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cosecha);
        var medida = CodigoMedida(cosecha.UnidadMedida);
        var kg = AKilogramos(cosecha.Cantidad, cosecha.UnidadMedida);
        LoteProduccionApiDto dto;
        if (string.IsNullOrEmpty(cosecha.Id))
        {
            var cultivoId = LeerId(cosecha.CultivoId)
                ?? throw new ServicioDatosException(ErroresDatos.Invalido("Selecciona el cultivo cosechado."));
            dto = await api.PostAsync<LoteProduccionApiDto>(
                ApiEndpoints.LotesProduccion,
                new GuardarLoteProduccionRequestDto(
                    CultivoId: cultivoId,
                    ProductoAgroId: await ProductoAsync(cosecha.Cultivo, cosecha.CultivoId, cancellationToken),
                    CantidadKg: kg,
                    UnidadMedida: medida,
                    Calidad: CodigoCalidad(cosecha.Calidad),
                    FechaCosecha: Fecha(cosecha.Fecha),
                    Responsable: Texto(cosecha.Responsable),
                    Observaciones: Texto(cosecha.Observaciones)),
                cancellationToken);
        }
        else
        {
            dto = await api.PatchAsync<LoteProduccionApiDto>(
                ApiEndpoints.LoteProduccion(cosecha.Id),
                new GuardarLoteProduccionRequestDto(
                    CantidadKg: kg,
                    UnidadMedida: medida,
                    Calidad: CodigoCalidad(cosecha.Calidad),
                    FechaCosecha: Fecha(cosecha.Fecha),
                    Responsable: cosecha.Responsable.Trim(),
                    Observaciones: cosecha.Observaciones.Trim()),
                cancellationToken);
            _nombres[cosecha.Id] = cosecha.Cultivo.Trim();
        }

        return cosecha with { Id = dto.Id ?? cosecha.Id, UnidadMedida = medida };
    }

    public async Task EliminarCosechaAsync(string id, CancellationToken cancellationToken = default)
    {
        await api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.LoteProduccion(id), cancellationToken: cancellationToken);
        _nombres.TryRemove(id, out _);
    }

    /// <summary>
    /// Producto del catálogo con ese nombre. Si el nombre es el del cultivo, el backend lo resuelve solo; si es otro y no
    /// existe, se crea.
    /// </summary>
    private async Task<int?> ProductoAsync(string nombre, string? cultivoId, CancellationToken cancellationToken)
    {
        var texto = nombre.Trim();
        var productos = await api.GetAsync<List<ProductoAgroApiDto>>(ApiEndpoints.ProductosAgro, cancellationToken);
        if (productos.FirstOrDefault(p => Igual(p.Nombre, texto)) is { } existente)
        {
            return LeerId(existente.Id);
        }

        var cultivos = await api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        if (cultivos.FirstOrDefault(c => c.Id == cultivoId) is { } cultivo && Igual(cultivo.NombreCultivo, texto))
        {
            return null;
        }

        var creado = await api.PostAsync<ProductoAgroApiDto>(
            ApiEndpoints.ProductosAgro,
            new CrearProductoAgroRequestDto(texto, Kg, $"Producto cosechado: {texto}"),
            cancellationToken);
        return LeerId(creado.Id);
    }

    // ── Mapeos (internos para las pruebas) ──

    internal sealed record Catalogos(
        IReadOnlyList<ProductoAgroApiDto> Productos,
        IReadOnlyList<CultivoApiDto> Cultivos,
        IReadOnlyList<LoteApiDto> Lotes,
        IReadOnlyList<UnidadProductivaDto> Unidades);

    internal Cosecha Mapear(LoteProduccionApiDto dto, Catalogos catalogos)
    {
        var id = dto.Id ?? string.Empty;
        var cultivo = catalogos.Cultivos.FirstOrDefault(c => c.Id == dto.CultivoId);
        var producto = catalogos.Productos.FirstOrDefault(p => p.Id == dto.ProductoAgroId);
        var lote = catalogos.Lotes.FirstOrDefault(l => l.Id == dto.LoteId);
        var unidad = catalogos.Unidades.FirstOrDefault(u => u.Id == lote?.UnidadProductivaId);
        // Las cosechas anteriores a PR1 no tienen unidad: son kg.
        var medida = string.IsNullOrWhiteSpace(dto.UnidadMedida) ? Kg : CodigoMedida(dto.UnidadMedida);
        var kg = dto.CantidadKg ?? 0;
        return new Cosecha(
            id,
            unidad?.Id ?? string.Empty,
            unidad?.Nombre ?? string.Empty,
            _nombres.TryGetValue(id, out var nombre) ? nombre : producto?.Nombre ?? cultivo?.NombreCultivo ?? string.Empty,
            medida == Toneladas ? kg / 1000 : kg,
            medida,
            LeerFecha(dto.FechaCosecha),
            dto.Responsable ?? string.Empty,
            LeerCalidad(dto.Calidad),
            dto.Observaciones ?? string.Empty,
            dto.LoteId,
            dto.SubLoteId,
            dto.CultivoId);
    }

    /// <summary>Unidades que acepta el backend; cualquier otro texto se guarda como kg.</summary>
    internal static readonly string[] UnidadesMedida = [Kg, Toneladas, "unidades", "cajas"];

    internal static string CodigoMedida(string? unidadMedida)
    {
        var codigo = unidadMedida?.Trim().ToLowerInvariant() ?? string.Empty;
        return UnidadesMedida.Contains(codigo) ? codigo : Kg;
    }

    internal static double AKilogramos(double cantidad, string unidadMedida) => unidadMedida == Toneladas ? cantidad * 1000 : cantidad;

    internal static string CodigoCalidad(CalidadCosecha calidad) => calidad switch
    {
        CalidadCosecha.Excelente => "excelente",
        CalidadCosecha.Regular => "regular",
        CalidadCosecha.Baja => "baja",
        _ => "buena",
    };

    internal static CalidadCosecha LeerCalidad(string? codigo) => codigo switch
    {
        "excelente" => CalidadCosecha.Excelente,
        "regular" => CalidadCosecha.Regular,
        "baja" => CalidadCosecha.Baja,
        _ => CalidadCosecha.Buena,
    };

    private static bool Igual(string? a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);

    private static DateOnly LeerFecha(string? texto) =>
        texto is { Length: >= 10 } && DateOnly.TryParseExact(texto[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : DateOnly.FromDateTime(DateTime.Today);

    private static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int? LeerId(string? id) => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
