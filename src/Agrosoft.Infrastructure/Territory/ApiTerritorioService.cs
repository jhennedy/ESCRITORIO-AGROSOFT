using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Territory;

/// <summary>
/// Territorio contra la API NestJS (PostgreSQL + PostGIS): unidades productivas, lotes, sublotes y cultivos.
/// </summary>
/// <remarks>
/// <para>Contrato documentado en docs/api/territorio.md. La autorización la decide el backend (territorio.ver/crear/editar;
/// eliminar solo el administrador) y las dependencias que impiden eliminar también: su mensaje 409 se muestra tal cual.</para>
/// <para>El backend no expone conteos ni el nombre del responsable: los totales de cada unidad (lotes, sublotes,
/// cultivos activos y área) se calculan aquí a partir de los GET de cada recurso, y los nombres salen de GET /usuarios.</para>
/// <para>El área y el centroide de lotes y sublotes los calcula PostGIS al guardar; el escritorio solo envía los vértices.</para>
/// </remarks>
public sealed class ApiTerritorioService(IApiClient api) : ITerritorioService
{
    // ── Unidades productivas ──

    public async Task<IReadOnlyList<UnidadProductiva>> ObtenerUnidadesAsync(CancellationToken cancellationToken = default)
    {
        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var sublotes = api.GetAsync<List<SubloteApiDto>>(ApiEndpoints.Sublotes, cancellationToken);
        var cultivos = api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        var nombres = ObtenerNombresAsync(cancellationToken);
        await Task.WhenAll(unidades, lotes, sublotes, cultivos, nombres);

        var resumen = new ResumenTerritorio(lotes.Result, sublotes.Result, cultivos.Result);
        return unidades.Result
            .Where(u => !string.IsNullOrEmpty(u.Id))
            .Select(u => MapearUnidad(u, resumen, nombres.Result))
            .ToList();
    }

    public async Task<UnidadProductiva?> ObtenerUnidadAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        if (!EsId(unidadId))
        {
            return null;
        }

        // Los totales de la unidad dependen de los demás recursos: se usa la misma consulta que el listado.
        var unidades = await ObtenerUnidadesAsync(cancellationToken);
        return unidades.FirstOrDefault(u => u.Id == unidadId);
    }

    public async Task<UnidadProductiva> GuardarUnidadAsync(UnidadProductiva unidad, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        var cuerpo = new GuardarUnidadProductivaRequestDto(
            unidad.Nombre.Trim(),
            unidad.Descripcion?.Trim() ?? string.Empty,
            LeerIdOpcional(unidad.ResponsableId, "responsable"),
            CodigoEstado(unidad.Estado));

        var dto = string.IsNullOrEmpty(unidad.Id)
            ? await api.PostAsync<UnidadProductivaDto>(ApiEndpoints.UnidadesProductivas, cuerpo, cancellationToken)
            : await api.PatchAsync<UnidadProductivaDto>(ApiEndpoints.UnidadProductiva(IdRuta(unidad.Id, "unidad productiva")), cuerpo, cancellationToken);

        var id = dto.Id ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
        return await ObtenerUnidadAsync(id, cancellationToken)
               ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
    }

    public Task<Result<bool>> EliminarUnidadAsync(string unidadId, CancellationToken cancellationToken = default) =>
        EliminarAsync(() => ApiEndpoints.UnidadProductiva(IdRuta(unidadId, "unidad productiva")), cancellationToken);

    // ── Lotes ──

    public async Task<IReadOnlyList<Lote>> ObtenerLotesAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        var lotes = await api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        return lotes.Where(l => l.UnidadProductivaId == unidadId).Select(MapearLote).OfType<Lote>().ToList();
    }

    public async Task<Lote> GuardarLoteAsync(Lote lote, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lote);
        var cuerpo = new GuardarLoteRequestDto(
            lote.Nombre.Trim(),
            LeerId(lote.UnidadId, "unidad productiva"),
            Coordenadas(lote.Poligono),
            lote.Descripcion?.Trim() ?? string.Empty,
            CodigoEstado(lote.Estado));

        var dto = string.IsNullOrEmpty(lote.Id)
            ? await api.PostAsync<LoteApiDto>(ApiEndpoints.Lotes, cuerpo, cancellationToken)
            : await api.PatchAsync<LoteApiDto>(ApiEndpoints.Lote(IdRuta(lote.Id, "lote")), cuerpo, cancellationToken);
        return MapearLote(dto) ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
    }

    public Task<Result<bool>> EliminarLoteAsync(string loteId, CancellationToken cancellationToken = default) =>
        EliminarAsync(() => ApiEndpoints.Lote(IdRuta(loteId, "lote")), cancellationToken);

    // ── Sublotes ──

    public async Task<IReadOnlyList<Sublote>> ObtenerSublotesAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var sublotes = api.GetAsync<List<SubloteApiDto>>(ApiEndpoints.Sublotes, cancellationToken);
        await Task.WhenAll(lotes, sublotes);

        var lotesDeLaUnidad = lotes.Result.Where(l => l.UnidadProductivaId == unidadId).Select(l => l.Id).ToHashSet();
        return sublotes.Result.Where(s => lotesDeLaUnidad.Contains(s.LoteId)).Select(MapearSublote).OfType<Sublote>().ToList();
    }

    public async Task<Sublote> GuardarSubloteAsync(Sublote sublote, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sublote);
        var cuerpo = new GuardarSubloteRequestDto(
            sublote.Nombre.Trim(),
            LeerId(sublote.LoteId, "lote"),
            Coordenadas(sublote.Poligono),
            sublote.Descripcion?.Trim() ?? string.Empty,
            CodigoEstado(sublote.Estado));

        var dto = string.IsNullOrEmpty(sublote.Id)
            ? await api.PostAsync<SubloteApiDto>(ApiEndpoints.Sublotes, cuerpo, cancellationToken)
            : await api.PatchAsync<SubloteApiDto>(ApiEndpoints.Sublote(IdRuta(sublote.Id, "sublote")), cuerpo, cancellationToken);
        return MapearSublote(dto) ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
    }

    public Task<Result<bool>> EliminarSubloteAsync(string subloteId, CancellationToken cancellationToken = default) =>
        EliminarAsync(() => ApiEndpoints.Sublote(IdRuta(subloteId, "sublote")), cancellationToken);

    // ── Cultivos ──

    public async Task<IReadOnlyList<Cultivo>> ObtenerCultivosAsync(string unidadId, CancellationToken cancellationToken = default)
    {
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var cultivos = api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        await Task.WhenAll(lotes, cultivos);

        var unidadPorLote = UnidadPorLote(lotes.Result);
        return cultivos.Result
            .Select(c => MapearCultivo(c, unidadPorLote))
            .OfType<Cultivo>()
            .Where(c => c.UnidadId == unidadId)
            .ToList();
    }

    public async Task<Cultivo> GuardarCultivoAsync(Cultivo cultivo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cultivo);
        var cuerpo = new GuardarCultivoRequestDto(
            cultivo.Nombre.Trim(),
            cultivo.Tipo.Trim(),
            cultivo.Descripcion?.Trim() ?? string.Empty,
            LeerId(cultivo.LoteId, "lote"),
            LeerIdOpcional(cultivo.SubloteId, "sublote"),
            LeerIdOpcional(cultivo.EncargadoId, "encargado"),
            Fecha(cultivo.FechaSiembra),
            cultivo.FechaFinalizacion is { } fin ? Fecha(fin) : null,
            cultivo.CostoTotal,
            CodigoEstado(cultivo.Estado));

        var dto = string.IsNullOrEmpty(cultivo.Id)
            ? await api.PostAsync<CultivoApiDto>(ApiEndpoints.Cultivos, cuerpo, cancellationToken)
            : await api.PatchAsync<CultivoApiDto>(ApiEndpoints.Cultivo(IdRuta(cultivo.Id, "cultivo")), cuerpo, cancellationToken);

        // La respuesta no trae la unidad: es la del lote, que no cambia al guardar el cultivo.
        var unidadPorLote = new Dictionary<string, string> { [dto.LoteId ?? cultivo.LoteId] = cultivo.UnidadId };
        var guardado = MapearCultivo(dto, unidadPorLote) ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);

        // imgCultivo no se envía (la foto del escritorio es un archivo local): se conserva la que había en pantalla.
        return guardado.Imagen is null ? guardado with { Imagen = cultivo.Imagen } : guardado;
    }

    public Task<Result<bool>> EliminarCultivoAsync(string cultivoId, CancellationToken cancellationToken = default) =>
        EliminarAsync(() => ApiEndpoints.Cultivo(IdRuta(cultivoId, "cultivo")), cancellationToken);

    public async Task<ContextoCultivo?> ObtenerContextoCultivoAsync(string cultivoId, CancellationToken cancellationToken = default)
    {
        if (!EsId(cultivoId))
        {
            return null;
        }

        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var sublotes = api.GetAsync<List<SubloteApiDto>>(ApiEndpoints.Sublotes, cancellationToken);
        var cultivos = api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        await Task.WhenAll(unidades, lotes, sublotes, cultivos);

        var cultivo = cultivos.Result.FirstOrDefault(c => c.Id == cultivoId);
        var lote = cultivo is null ? null : lotes.Result.FirstOrDefault(l => l.Id == cultivo.LoteId);
        var unidad = lote is null ? null : unidades.Result.FirstOrDefault(u => u.Id == lote.UnidadProductivaId);
        var sublote = cultivo?.SubloteId is { } subloteId ? sublotes.Result.FirstOrDefault(s => s.Id == subloteId) : null;
        if (cultivo is null || lote is null || unidad is null || (cultivo.SubloteId is not null && sublote is null))
        {
            return null;
        }

        return new ContextoCultivo(
            cultivo.Id!, cultivo.NombreCultivo ?? string.Empty,
            unidad.Id!, unidad.Nombre ?? string.Empty,
            lote.Id!, lote.Nombre ?? string.Empty,
            sublote?.Id, sublote?.Nombre);
    }

    /// <summary>Usuarios activos de GET /usuarios (cualquier rol), ordenados por nombre.</summary>
    public async Task<IReadOnlyList<PersonaResponsable>> ObtenerResponsablesAsync(CancellationToken cancellationToken = default)
    {
        var usuarios = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);
        return usuarios
            .Where(u => !string.IsNullOrEmpty(u.Id) && !string.Equals(u.Estado, "inactivo", StringComparison.OrdinalIgnoreCase))
            .Select(u => new PersonaResponsable(u.Id!, NombreCompleto(u)))
            .OrderBy(p => p.NombreCompleto, StringComparer.CurrentCulture)
            .ToList();
    }

    // ── Eliminación ──

    /// <summary>
    /// DELETE con el resultado que espera el diálogo de eliminación: los rechazos del backend (dependencias 409,
    /// sin permiso 403, no encontrado 404, sin conexión…) se devuelven como fallo con su mensaje, sin excepción.
    /// </summary>
    private async Task<Result<bool>> EliminarAsync(Func<string> ruta, CancellationToken cancellationToken)
    {
        try
        {
            await api.EnviarAsync(HttpMethod.Delete, ruta(), cancellationToken: cancellationToken);
            return Result<bool>.Exito(true);
        }
        catch (ServicioDatosException ex)
        {
            return Result<bool>.Fallo(ex.Error);
        }
    }

    /// <summary>
    /// Nombres de los usuarios por id, para mostrar el responsable de cada unidad. Si el rol actual no puede consultar
    /// /usuarios, las unidades se muestran igualmente, sin nombre de responsable.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, string>> ObtenerNombresAsync(CancellationToken cancellationToken)
    {
        try
        {
            var usuarios = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);
            return usuarios.Where(u => !string.IsNullOrEmpty(u.Id)).ToDictionary(u => u.Id!, NombreCompleto);
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return new Dictionary<string, string>();
        }
    }

    // ── Mapeos (internos para las pruebas) ──

    internal static UnidadProductiva MapearUnidad(UnidadProductivaDto dto, ResumenTerritorio resumen, IReadOnlyDictionary<string, string> nombres)
    {
        var id = dto.Id ?? string.Empty;
        var responsable = dto.ResponsableId is { } responsableId && nombres.TryGetValue(responsableId, out var nombre) ? nombre : string.Empty;
        return new UnidadProductiva(
            id,
            dto.Nombre ?? string.Empty,
            dto.Descripcion ?? string.Empty,
            dto.ResponsableId,
            responsable,
            LeerEstadoUnidad(dto.Estado),
            LeerFecha(dto.CreatedAt) ?? DateOnly.MinValue,
            resumen.Lotes(id),
            resumen.Sublotes(id),
            resumen.CultivosActivos(id),
            Math.Round(resumen.AreaM2(id) / 10000, 2));
    }

    internal static Lote? MapearLote(LoteApiDto dto)
    {
        if (string.IsNullOrEmpty(dto.Id))
        {
            return null;
        }

        var poligono = LeerPoligono(dto.Geom);
        return new Lote(
            dto.Id,
            dto.UnidadProductivaId ?? string.Empty,
            dto.Nombre ?? string.Empty,
            LeerEstadoArea(dto.Estado),
            dto.Descripcion ?? string.Empty,
            poligono,
            dto.AreaM2 ?? 0,
            LeerPunto(dto.Centroide) ?? Promedio(poligono));
    }

    internal static Sublote? MapearSublote(SubloteApiDto dto)
    {
        if (string.IsNullOrEmpty(dto.Id))
        {
            return null;
        }

        var poligono = LeerPoligono(dto.Geom);
        return new Sublote(
            dto.Id,
            dto.LoteId ?? string.Empty,
            dto.Nombre ?? string.Empty,
            LeerEstadoArea(dto.Estado),
            dto.Descripcion ?? string.Empty,
            poligono,
            dto.AreaM2 ?? 0,
            LeerPunto(dto.Centroide) ?? Promedio(poligono));
    }

    internal static Cultivo? MapearCultivo(CultivoApiDto dto, IReadOnlyDictionary<string, string> unidadPorLote)
    {
        if (string.IsNullOrEmpty(dto.Id) || string.IsNullOrEmpty(dto.LoteId))
        {
            return null;
        }

        return new Cultivo(
            dto.Id,
            unidadPorLote.TryGetValue(dto.LoteId, out var unidadId) ? unidadId : string.Empty,
            dto.LoteId,
            dto.SubloteId,
            dto.NombreCultivo ?? string.Empty,
            dto.TipoCultivo ?? string.Empty,
            LeerFecha(dto.FechaSiembra) ?? DateOnly.MinValue,
            LeerFecha(dto.FechaFinalizacion),
            LeerEstadoCultivo(dto.Estado),
            dto.EncargadoId,
            dto.Descripcion ?? string.Empty,
            dto.CostoTotal ?? 0m,
            EsUrlRemota(dto.ImgCultivo) ? dto.ImgCultivo : null);
    }

    /// <summary>
    /// Vértices del anillo exterior en el orden del escritorio (latitud, longitud), sin repetir el primer punto.
    /// GeoJSON usa [lng, lat] y cierra el anillo.
    /// </summary>
    internal static IReadOnlyList<PuntoGeografico> LeerPoligono(PoligonoGeoJsonDto? geom)
    {
        var anillo = geom?.Coordinates?.FirstOrDefault();
        if (anillo is null)
        {
            return [];
        }

        var puntos = anillo.Where(p => p.Count >= 2).Select(p => new PuntoGeografico(p[1], p[0])).ToList();
        if (puntos.Count > 1 && puntos[0] == puntos[^1])
        {
            puntos.RemoveAt(puntos.Count - 1);
        }

        return puntos;
    }

    internal static IReadOnlyList<CoordenadaDto> Coordenadas(IReadOnlyList<PuntoGeografico> poligono)
    {
        if (poligono.Count < 3)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("El polígono necesita al menos 3 vértices."));
        }

        return poligono.Select(p => new CoordenadaDto(p.Latitud, p.Longitud)).ToList();
    }

    // Códigos de estado del backend. Unidad: lista cerrada de CrearUnidadProductivaDto. Lote, sublote y cultivo: texto
    // libre en el backend; se usan los mismos códigos en minúsculas y snake_case (el cultivo nace "activo" por defecto).

    internal static string CodigoEstado(EstadoUnidad estado) => estado switch
    {
        EstadoUnidad.EnSeguimiento => "en_seguimiento",
        EstadoUnidad.EnRiesgo => "en_riesgo",
        EstadoUnidad.Inactiva => "inactiva",
        _ => "activa",
    };

    internal static string CodigoEstado(EstadoArea estado) => estado == EstadoArea.Inactivo ? "inactivo" : "activo";

    internal static string CodigoEstado(EstadoCultivo estado) => estado switch
    {
        EstadoCultivo.EnDesarrollo => "en_desarrollo",
        EstadoCultivo.Finalizado => "finalizado",
        EstadoCultivo.Cancelado => "cancelado",
        _ => "activo",
    };

    internal static EstadoUnidad LeerEstadoUnidad(string? estado) => Normalizar(estado) switch
    {
        "en_seguimiento" => EstadoUnidad.EnSeguimiento,
        "en_riesgo" => EstadoUnidad.EnRiesgo,
        "inactiva" or "inactivo" => EstadoUnidad.Inactiva,
        _ => EstadoUnidad.Activa,
    };

    internal static EstadoArea LeerEstadoArea(string? estado) =>
        Normalizar(estado) is "inactivo" or "inactiva" ? EstadoArea.Inactivo : EstadoArea.Activo;

    internal static EstadoCultivo LeerEstadoCultivo(string? estado) => Normalizar(estado) switch
    {
        "en_desarrollo" => EstadoCultivo.EnDesarrollo,
        "finalizado" or "finalizada" or "cosechado" => EstadoCultivo.Finalizado,
        "cancelado" or "cancelada" => EstadoCultivo.Cancelado,
        _ => EstadoCultivo.Activo,
    };

    private static string Normalizar(string? estado) =>
        (estado ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '_');

    /// <summary>Acepta "2026-01-15" o una fecha ISO completa ("2026-01-15T10:00:00.000Z").</summary>
    internal static DateOnly? LeerFecha(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return fecha;
        }

        return DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instante)
            ? DateOnly.FromDateTime(instante.LocalDateTime)
            : null;
    }

    private static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static PuntoGeografico? LeerPunto(PuntoGeoJsonDto? punto) =>
        punto?.Coordinates is { Count: >= 2 } c ? new PuntoGeografico(c[1], c[0]) : null;

    private static PuntoGeografico Promedio(IReadOnlyList<PuntoGeografico> puntos) =>
        puntos.Count == 0 ? new PuntoGeografico(0, 0) : new(puntos.Average(p => p.Latitud), puntos.Average(p => p.Longitud));

    private static bool EsUrlRemota(string? valor) =>
        Uri.TryCreate(valor, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string NombreCompleto(UsuarioGestionDto u) => $"{u.Nombre} {u.Apellido}".Trim();

    private static bool EsId(string? id) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0;

    /// <summary>Los identificadores del backend son enteros; uno del modo simulado ("lot-1") no existe en la API.</summary>
    private static int LeerId(string? id, string registro) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido($"El identificador del {registro} no es válido para el servidor."));

    private static string IdRuta(string? id, string registro) =>
        LeerId(id, registro).ToString(CultureInfo.InvariantCulture);

    private static int? LeerIdOpcional(string? id, string registro) =>
        string.IsNullOrWhiteSpace(id) ? null : LeerId(id, registro);

    private static Dictionary<string, string> UnidadPorLote(IEnumerable<LoteApiDto> lotes) =>
        lotes.Where(l => !string.IsNullOrEmpty(l.Id) && !string.IsNullOrEmpty(l.UnidadProductivaId))
            .ToDictionary(l => l.Id!, l => l.UnidadProductivaId!);

    /// <summary>Totales por unidad calculados a partir de los listados de lotes, sublotes y cultivos.</summary>
    internal sealed class ResumenTerritorio
    {
        private readonly ILookup<string, LoteApiDto> _lotesPorUnidad;
        private readonly Dictionary<string, string> _unidadPorLote;
        private readonly ILookup<string, string> _sublotesPorUnidad;
        private readonly ILookup<string, CultivoApiDto> _cultivosPorUnidad;

        public ResumenTerritorio(IEnumerable<LoteApiDto> lotes, IEnumerable<SubloteApiDto> sublotes, IEnumerable<CultivoApiDto> cultivos)
        {
            var listaLotes = lotes.Where(l => !string.IsNullOrEmpty(l.Id)).ToList();
            _unidadPorLote = UnidadPorLote(listaLotes);
            _lotesPorUnidad = listaLotes.ToLookup(l => l.UnidadProductivaId ?? string.Empty);
            _sublotesPorUnidad = sublotes
                .Where(s => s.LoteId is not null && _unidadPorLote.ContainsKey(s.LoteId))
                .ToLookup(s => _unidadPorLote[s.LoteId!], s => s.Id ?? string.Empty);
            _cultivosPorUnidad = cultivos
                .Where(c => c.LoteId is not null && _unidadPorLote.ContainsKey(c.LoteId))
                .ToLookup(c => _unidadPorLote[c.LoteId!]);
        }

        public int Lotes(string unidadId) => _lotesPorUnidad[unidadId].Count();

        public int Sublotes(string unidadId) => _sublotesPorUnidad[unidadId].Count();

        /// <summary>Cultivos en curso (activo o en desarrollo), como "Cultivos activos" en la tarjeta del prototipo.</summary>
        public int CultivosActivos(string unidadId) =>
            _cultivosPorUnidad[unidadId].Count(c => LeerEstadoCultivo(c.Estado) is EstadoCultivo.Activo or EstadoCultivo.EnDesarrollo);

        public double AreaM2(string unidadId) => _lotesPorUnidad[unidadId].Sum(l => l.AreaM2 ?? 0);
    }
}
