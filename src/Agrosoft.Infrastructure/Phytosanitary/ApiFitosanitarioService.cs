using System.Collections.Concurrent;
using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Phytosanitary;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Phytosanitary;

/// <summary>
/// Control fitosanitario contra la API NestJS: contingencias (con fotografías) y tratamientos con su aprobación.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/fitosanitario.md. Los permisos los decide el backend (fitosanitario.ver/crear/editar/
/// eliminar/aprobar) y su mensaje se muestra tal cual.</para>
/// <para>El backend decide la aprobación al crear: el tratamiento del administrador nace aprobado y el del técnico,
/// pendiente. Corregir uno rechazado lo vuelve a dejar pendiente. Uno aprobado solo cambia de estado.</para>
/// <para>El responsable de una contingencia es quien la registró: el backend no guarda otro. Si se cambia al editar,
/// el cambio se conserva en memoria mientras la aplicación está abierta (pendiente FI1).</para>
/// </remarks>
public sealed class ApiFitosanitarioService(IApiClient api) : IFitosanitarioService
{
    /// <summary>~450 KB: el backend limita cada imagen a 600.000 caracteres en base64.</summary>
    internal const int TamanoMaximoImagen = 450_000;

    /// <summary>FI1: responsables editados que el backend no guarda (id de contingencia → nombre).</summary>
    private readonly ConcurrentDictionary<string, string> _responsables = new();

    // ── Contingencias ──

    public async Task<IReadOnlyList<Contingencia>> ObtenerContingenciasAsync(CancellationToken cancellationToken = default)
    {
        var filas = await api.GetAsync<List<ContingenciaApiDto>>(ApiEndpoints.Contingencias, cancellationToken);
        return filas.Where(f => !string.IsNullOrEmpty(f.Id)).Select(MapearContingencia).ToList();
    }

    public async Task<Contingencia> GuardarContingenciaAsync(Contingencia contingencia, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contingencia);
        ContingenciaApiDto dto;
        if (string.IsNullOrEmpty(contingencia.Id))
        {
            var cultivoId = LeerId(contingencia.CultivoId);
            var loteId = LeerId(contingencia.LoteId);
            if (cultivoId is null && loteId is null)
            {
                throw new ServicioDatosException(ErroresDatos.Invalido("Indica el cultivo o el lote afectado."));
            }

            var cuerpo = new GuardarContingenciaRequestDto(
                Nombre: contingencia.Nombre.Trim(),
                Tipo: contingencia.Tipo,
                EpaId: await BuscarEpaAsync(contingencia.Nombre, cancellationToken),
                CultivoId: cultivoId,
                LoteId: cultivoId is null ? loteId : null,
                SubLoteId: cultivoId is null ? LeerId(contingencia.SubloteId) : null,
                Zona: Texto(contingencia.Zona),
                Fecha: Fecha(contingencia.Fecha),
                Gravedad: CodigoGravedad(contingencia.Gravedad),
                Estado: CodigoEstado(contingencia.Estado),
                Descripcion: contingencia.Descripcion.Trim(),
                Evidencias: contingencia.Fotos is { Count: > 0 } fotos ? await LeerFotosAsync(fotos, cancellationToken) : null);
            dto = await api.PostAsync<ContingenciaApiDto>(ApiEndpoints.Contingencias, cuerpo, cancellationToken);
        }
        else
        {
            var cuerpo = new GuardarContingenciaRequestDto(
                Nombre: contingencia.Nombre.Trim(),
                Tipo: contingencia.Tipo.Trim(),
                Zona: contingencia.Zona.Trim(),
                Fecha: Fecha(contingencia.Fecha),
                Gravedad: CodigoGravedad(contingencia.Gravedad),
                Estado: CodigoEstado(contingencia.Estado),
                Descripcion: contingencia.Descripcion.Trim());
            dto = await api.PatchAsync<ContingenciaApiDto>(ApiEndpoints.Contingencia(contingencia.Id), cuerpo, cancellationToken);
        }

        var guardada = MapearContingencia(dto);
        if (!string.IsNullOrWhiteSpace(contingencia.Responsable) && contingencia.Responsable != (dto.RegistradoPor ?? string.Empty))
        {
            _responsables[guardada.Id] = contingencia.Responsable.Trim();
            guardada = guardada with { Responsable = contingencia.Responsable.Trim() };
        }

        return guardada;
    }

    public async Task EliminarContingenciaAsync(string id, CancellationToken cancellationToken = default)
    {
        await api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.Contingencia(id), cancellationToken: cancellationToken);
        _responsables.TryRemove(id, out _);
    }

    // ── Tratamientos ──

    public async Task<IReadOnlyList<Tratamiento>> ObtenerTratamientosAsync(CancellationToken cancellationToken = default)
    {
        var filas = await api.GetAsync<List<TratamientoApiDto>>(ApiEndpoints.Tratamientos, cancellationToken);
        return filas.Where(f => !string.IsNullOrEmpty(f.Id)).Select(MapearTratamiento).ToList();
    }

    public async Task<Tratamiento> GuardarTratamientoAsync(Tratamiento tratamiento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tratamiento);
        if (string.IsNullOrEmpty(tratamiento.Id))
        {
            var cultivoId = LeerId(tratamiento.CultivoId)
                ?? throw new ServicioDatosException(ErroresDatos.Invalido("Selecciona el cultivo que recibe el tratamiento."));
            var creado = await api.PostAsync<TratamientoApiDto>(
                ApiEndpoints.Tratamientos,
                CuerpoCompleto(tratamiento, cultivoId, await BuscarContingenciaAsync(tratamiento.Origen, tratamiento.CultivoId, cancellationToken)),
                cancellationToken);
            return MapearTratamiento(creado);
        }

        var actual = await api.GetAsync<TratamientoApiDto>(ApiEndpoints.Tratamiento(tratamiento.Id), cancellationToken);
        var aprobacionActual = LeerAprobacion(actual.Aprobacion);

        // Decisión del administrador sobre uno pendiente.
        if (aprobacionActual == AprobacionTratamiento.Pendiente && tratamiento.Aprobacion != AprobacionTratamiento.Pendiente)
        {
            var decidido = await api.PostAsync<TratamientoApiDto>(
                ApiEndpoints.AprobacionTratamiento(tratamiento.Id),
                new DecidirAprobacionRequestDto(
                    tratamiento.Aprobacion == AprobacionTratamiento.Aprobado ? "aprobado" : "rechazado",
                    Texto(tratamiento.Observaciones)),
                cancellationToken);
            return MapearTratamiento(decidido);
        }

        // Aprobado: el backend solo admite cambiar el estado.
        var cuerpo = aprobacionActual == AprobacionTratamiento.Aprobado
            ? new GuardarTratamientoRequestDto(Estado: CodigoEstado(tratamiento.Estado))
            : CuerpoCompleto(
                tratamiento,
                CultivoId: null,
                await BuscarContingenciaAsync(tratamiento.Origen, tratamiento.CultivoId ?? actual.CultivoId, cancellationToken));
        var editado = await api.PatchAsync<TratamientoApiDto>(ApiEndpoints.Tratamiento(tratamiento.Id), cuerpo, cancellationToken);
        return MapearTratamiento(editado);
    }

    // ── Listas de los formularios ──

    public async Task<OpcionesFitosanitario> ObtenerOpcionesAsync(string? cultivoId, CancellationToken cancellationToken = default)
    {
        var epas = LeerOpcionalAsync(() => api.GetAsync<List<EpaApiDto>>(ApiEndpoints.Epas, cancellationToken));
        var usuarios = LeerOpcionalAsync(() => api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken));
        var contingencias = api.GetAsync<List<ContingenciaApiDto>>(ApiEndpoints.Contingencias, cancellationToken);
        await Task.WhenAll(epas, usuarios, contingencias);

        var origenes = contingencias.Result
            .Where(c => cultivoId is null || c.CultivoId == cultivoId)
            .Select(c => c.Nombre ?? string.Empty)
            .Where(n => n.Length > 0)
            .Distinct()
            .Append(OpcionesFitosanitario.OrigenPreventivo)
            .ToList();

        return new OpcionesFitosanitario(
            (epas.Result ?? []).Select(e => e.Nombre ?? string.Empty).Where(n => n.Length > 0).Distinct().ToList(),
            (usuarios.Result ?? [])
                .Where(u => string.Equals(u.Estado, "activo", StringComparison.OrdinalIgnoreCase))
                .Select(u => $"{u.Nombre} {u.Apellido}".Trim())
                .Where(n => n.Length > 0)
                .Distinct()
                .ToList(),
            origenes);
    }

    // ── Apoyo ──

    private static GuardarTratamientoRequestDto CuerpoCompleto(Tratamiento t, int? CultivoId, int? contingenciaId) => new(
        Nombre: t.Nombre.Trim(),
        Tipo: t.Tipo,
        CultivoId: CultivoId,
        FechaAplicacion: Fecha(t.FechaAplicacion),
        Responsable: t.Responsable.Trim(),
        Producto: t.Producto.Trim(),
        Dosis: t.Dosis.Trim(),
        MetodoAplicacion: t.Metodo,
        ContingenciaId: contingenciaId,
        Estado: CodigoEstado(t.Estado),
        Costo: t.Costo);

    /// <summary>Contingencia de origen por nombre, dentro del cultivo si se conoce. "Aplicación preventiva" no tiene.</summary>
    private async Task<int?> BuscarContingenciaAsync(string origen, string? cultivoId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(origen) || origen == OpcionesFitosanitario.OrigenPreventivo)
        {
            return null;
        }

        var contingencias = await api.GetAsync<List<ContingenciaApiDto>>(ApiEndpoints.Contingencias, cancellationToken);
        var encontrada = contingencias.FirstOrDefault(c => c.Nombre == origen && (cultivoId is null || c.CultivoId == cultivoId))
                         ?? contingencias.FirstOrDefault(c => c.Nombre == origen);
        return LeerId(encontrada?.Id);
    }

    /// <summary>EPA del catálogo con ese nombre (sin distinguir mayúsculas). Sin permiso o sin coincidencia: ninguna.</summary>
    private async Task<int?> BuscarEpaAsync(string nombre, CancellationToken cancellationToken)
    {
        var epas = await LeerOpcionalAsync(() => api.GetAsync<List<EpaApiDto>>(ApiEndpoints.Epas, cancellationToken));
        var epa = epas?.FirstOrDefault(e => string.Equals(e.Nombre?.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase));
        return LeerId(epa?.Id);
    }

    /// <summary>Una lista auxiliar a la que el rol no tiene acceso no impide usar el formulario.</summary>
    private static async Task<List<T>?> LeerOpcionalAsync<T>(Func<Task<List<T>>> consulta)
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

    internal static async Task<List<string>> LeerFotosAsync(IReadOnlyList<string> rutas, CancellationToken cancellationToken)
    {
        if (rutas.Count > 6)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("Puedes adjuntar hasta 6 fotografías."));
        }

        var fotos = new List<string>(rutas.Count);
        foreach (var ruta in rutas)
        {
            var tipo = Path.GetExtension(ruta).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "jpeg",
                ".png" => "png",
                ".webp" => "webp",
                _ => throw new ServicioDatosException(ErroresDatos.Invalido("Las fotografías deben ser JPG, PNG o WEBP.")),
            };
            var bytes = await File.ReadAllBytesAsync(ruta, cancellationToken);
            if (bytes.Length > TamanoMaximoImagen)
            {
                throw new ServicioDatosException(ErroresDatos.Invalido(
                    $"La fotografía «{Path.GetFileName(ruta)}» supera 450 KB, el máximo que acepta el servidor."));
            }

            fotos.Add($"data:image/{tipo};base64,{Convert.ToBase64String(bytes)}");
        }

        return fotos;
    }

    // ── Mapeos (internos para las pruebas) ──

    internal Contingencia MapearContingencia(ContingenciaApiDto dto)
    {
        var id = dto.Id ?? string.Empty;
        var ubicacion = string.Join(" · ", new[] { dto.Lote, dto.Sublote }.Where(t => !string.IsNullOrWhiteSpace(t)));
        return new Contingencia(
            id,
            dto.Nombre ?? string.Empty,
            dto.UnidadProductivaId ?? string.Empty,
            dto.Unidad ?? string.Empty,
            dto.Tipo ?? string.Empty,
            string.IsNullOrWhiteSpace(dto.Zona) ? ubicacion : dto.Zona,
            LeerFecha(dto.Fecha),
            dto.Descripcion ?? string.Empty,
            LeerGravedad(dto.Gravedad),
            LeerEstadoContingencia(dto.Estado),
            _responsables.TryGetValue(id, out var responsable) ? responsable : dto.RegistradoPor ?? string.Empty,
            dto.TotalEvidencias ?? 0,
            dto.LoteId,
            dto.SubLoteId,
            dto.CultivoId);
    }

    internal static Tratamiento MapearTratamiento(TratamientoApiDto dto)
    {
        var deAdministrador = dto.AutoAprobado == true;
        return new Tratamiento(
            dto.Id ?? string.Empty,
            dto.Nombre ?? string.Empty,
            dto.Tipo ?? string.Empty,
            dto.Cultivo ?? string.Empty,
            dto.Unidad ?? string.Empty,
            dto.Lote ?? string.Empty,
            string.IsNullOrWhiteSpace(dto.Sublote) ? "Sin sublote" : dto.Sublote,
            LeerFecha(dto.FechaAplicacion),
            dto.Responsable ?? string.Empty,
            dto.Producto ?? string.Empty,
            dto.Dosis ?? string.Empty,
            dto.MetodoAplicacion ?? string.Empty,
            string.IsNullOrWhiteSpace(dto.Contingencia) ? OpcionesFitosanitario.OrigenPreventivo : dto.Contingencia,
            LeerEstadoTratamiento(dto.Estado),
            LeerAprobacion(dto.Aprobacion),
            dto.Costo ?? 0,
            dto.Observaciones ?? string.Empty,
            deAdministrador ? Rol.Administrador : Rol.Tecnico,
            dto.RegistradoPorId,
            deAdministrador ? null : dto.AprobadoPor,
            dto.CultivoId);
    }

    internal static string CodigoGravedad(GravedadContingencia g) => g switch
    {
        GravedadContingencia.Baja => "baja",
        GravedadContingencia.Media => "media",
        GravedadContingencia.Alta => "alta",
        _ => "critica",
    };

    internal static GravedadContingencia LeerGravedad(string? codigo) => codigo switch
    {
        "baja" => GravedadContingencia.Baja,
        "alta" => GravedadContingencia.Alta,
        "critica" => GravedadContingencia.Critica,
        _ => GravedadContingencia.Media,
    };

    internal static string CodigoEstado(EstadoContingencia e) => e switch
    {
        EstadoContingencia.EnSeguimiento => "en_seguimiento",
        EstadoContingencia.Resuelta => "resuelta",
        EstadoContingencia.Cerrada => "cerrada",
        _ => "activa",
    };

    internal static EstadoContingencia LeerEstadoContingencia(string? codigo) => codigo switch
    {
        "en_seguimiento" => EstadoContingencia.EnSeguimiento,
        "resuelta" => EstadoContingencia.Resuelta,
        "cerrada" => EstadoContingencia.Cerrada,
        _ => EstadoContingencia.Activa,
    };

    internal static string CodigoEstado(EstadoTratamiento e) => e switch
    {
        EstadoTratamiento.EnEjecucion => "en_ejecucion",
        EstadoTratamiento.Seguimiento => "seguimiento",
        EstadoTratamiento.Finalizado => "finalizado",
        _ => "programado",
    };

    internal static EstadoTratamiento LeerEstadoTratamiento(string? codigo) => codigo switch
    {
        "en_ejecucion" => EstadoTratamiento.EnEjecucion,
        "seguimiento" => EstadoTratamiento.Seguimiento,
        "finalizado" => EstadoTratamiento.Finalizado,
        _ => EstadoTratamiento.Programado,
    };

    internal static AprobacionTratamiento LeerAprobacion(string? codigo) => codigo switch
    {
        "aprobado" => AprobacionTratamiento.Aprobado,
        "rechazado" => AprobacionTratamiento.Rechazado,
        _ => AprobacionTratamiento.Pendiente,
    };

    private static DateOnly LeerFecha(string? texto) =>
        texto is { Length: >= 10 } && DateOnly.TryParseExact(texto[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : DateOnly.FromDateTime(DateTime.Today);

    private static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int? LeerId(string? id) => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
