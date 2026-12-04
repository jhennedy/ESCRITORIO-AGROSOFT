using System.Globalization;
using System.Text.Json;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;
using Agrosoft.Infrastructure.Inventory;

namespace Agrosoft.Infrastructure.Activities;

/// <summary>
/// Actividades contra la API NestJS (produccion/actividad). Ver docs/api/actividades.md.
/// </summary>
/// <remarks>
/// <para>El backend guarda la actividad por <c>cultivoId</c> (lote y sublote los deduce del cultivo), los responsables por
/// <c>usuarioId</c> y las reservas por <c>insumoId</c>. El escritorio trabaja con nombres, así que aquí se traducen con
/// las listas reales de cultivos, usuarios e insumos; si un nombre no existe se informa sin enviar nada.</para>
/// <para>Reservar insumos y herramientas en el servidor solo es posible al registrar la actividad (POST /actividades, que
/// valida el disponible y suma <c>stockReservado</c>). Completarla (POST :id/completar) descuenta lo usado, libera la
/// reserva y suma los costos al cultivo. El uso real que se anota antes de completar se guarda en memoria y se envía al
/// completar.</para>
/// <para>La pantalla es la del prototipo: lo que el backend todavía no puede guardar (reservas añadidas después de
/// registrar y el proveedor de un servicio) se conserva en memoria mientras la aplicación está abierta, sin enviarlo.
/// Ver «Pendientes del backend» en docs/api/actividades.md.</para>
/// </remarks>
public sealed class ApiActividadesService(IApiClient api) : IActividadesService
{
    private static readonly string[] TiposHerramienta = ["HERRAMIENTA", "MAQUINARIA"];

    /// <summary>Último detalle leído de cada actividad, para enviar solo lo que cambió.</summary>
    private readonly Dictionary<string, (DetalleActividad Detalle, ActividadApiDto Dto)> _leidos = [];

    /// <summary>Uso real anotado y aún no enviado (actividad → insumo → cantidad usada).</summary>
    private readonly Dictionary<string, Dictionary<int, double>> _usoPendiente = [];

    /// <summary>Filas que el backend aún no puede guardar (solo en memoria; ver la nota de la clase).</summary>
    private readonly Dictionary<string, SinGuardar> _sinGuardar = [];

    /// <summary>Insumos y herramientas que vinieron del servidor en la última lectura del detalle.</summary>
    private readonly Dictionary<string, (int Insumos, int Herramientas)> _delServidor = [];

    private sealed record SinGuardar(
        IReadOnlyList<InsumoActividad> Insumos,
        IReadOnlyList<HerramientaActividad> Herramientas,
        IReadOnlyDictionary<int, string> Proveedores)
    {
        public static SinGuardar Vacio { get; } = new([], [], new Dictionary<int, string>());
    }

    private readonly Lock _candado = new();

    // ── Consultas ──

    public async Task<IReadOnlyList<Actividad>> ObtenerActividadesAsync(CancellationToken cancellationToken = default)
    {
        var actividades = api.GetAsync<List<ActividadApiDto>>(ApiEndpoints.Actividades, cancellationToken);
        var contexto = ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
        await Task.WhenAll(actividades, contexto);
        return actividades.Result
            .Where(a => !string.IsNullOrEmpty(a.Id))
            .Select(a => Mapear(a, contexto.Result))
            .OrderByDescending(a => a.Fecha.ToDateTime(a.Hora))
            .ToList();
    }

    public async Task<Actividad?> ObtenerActividadAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!InsumoMapper.EsId(id))
        {
            return null;
        }

        try
        {
            var dto = api.GetAsync<ActividadApiDto>(ApiEndpoints.Actividad(id), cancellationToken);
            var contexto = ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
            await Task.WhenAll(dto, contexto);
            return Mapear(dto.Result, contexto.Result);
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.NoEncontrado.Codigo)
        {
            return null;
        }
    }

    public async Task<DetalleActividad> ObtenerDetalleAsync(string id, CancellationToken cancellationToken = default)
    {
        var dto = api.GetAsync<ActividadApiDto>(ApiEndpoints.Actividad(id), cancellationToken);
        var evidencias = api.GetAsync<List<EvidenciaApiDto>>(ApiEndpoints.EvidenciasDeActividad(id), cancellationToken);
        var contexto = ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
        await Task.WhenAll(dto, evidencias, contexto);

        var detalle = MapearDetalle(dto.Result, evidencias.Result.Where(e => e.ActividadId is null || e.ActividadId == id).ToList(), contexto.Result);
        lock (_candado)
        {
            if (_usoPendiente.TryGetValue(id, out var pendiente))
            {
                detalle = detalle with { Insumos = detalle.Insumos.Select(i => AplicarPendiente(i, pendiente, contexto.Result)).ToList() };
            }

            _delServidor[id] = (detalle.Insumos.Count, detalle.Herramientas.Count);
            if (_sinGuardar.TryGetValue(id, out var locales))
            {
                detalle = detalle with
                {
                    Insumos = [.. detalle.Insumos, .. locales.Insumos],
                    Herramientas = [.. detalle.Herramientas, .. locales.Herramientas],
                    Servicios = detalle.Servicios
                        .Select((s, i) => locales.Proveedores.TryGetValue(i, out var proveedor) ? s with { Proveedor = proveedor } : s)
                        .ToList(),
                };
            }

            _leidos[id] = (detalle, dto.Result);
        }

        return detalle;
    }

    public async Task<IReadOnlyList<InsumoReservable>> ObtenerInsumosReservablesAsync(CancellationToken cancellationToken = default)
    {
        var contexto = await ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
        return contexto.Insumos
            .Where(i => !EsHerramienta(i) && Activo(i))
            .Select(i => new InsumoReservable(
                i.Id!, i.Nombre ?? string.Empty, i.UnidadUso ?? string.Empty, contexto.Catalogos!.NombreAlmacen(i.AlmacenId),
                i.StockUso ?? 0, Math.Max(0, (i.StockUso ?? 0) - (i.StockReservado ?? 0)), i.PrecioUnitarioUso ?? 0))
            .ToList();
    }

    public async Task<IReadOnlyList<HerramientaReservable>> ObtenerHerramientasReservablesAsync(CancellationToken cancellationToken = default)
    {
        var actividades = api.GetAsync<List<ActividadApiDto>>(ApiEndpoints.Actividades, cancellationToken);
        var contexto = ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
        await Task.WhenAll(actividades, contexto);

        // Una herramienta queda ocupada mientras la actividad que la tiene no esté completada (contarOcupadas del backend).
        var ocupadas = actividades.Result
            .Where(a => LeerEstado(a.Estado) != EstadoActividad.Completada)
            .SelectMany(a => a.Herramientas ?? [])
            .GroupBy(h => h.InsumoId)
            .ToDictionary(g => g.Key ?? string.Empty, g => g.Count());

        return contexto.Result.Insumos
            .Where(i => EsHerramienta(i) && Activo(i))
            .Select(i =>
            {
                var total = (int)Math.Round(i.StockPresentacion ?? 0);
                return new HerramientaReservable(
                    i.Id!, i.Nombre ?? string.Empty, total, Math.Max(0, total - ocupadas.GetValueOrDefault(i.Id!)),
                    TipoHerramienta(i.TipoInsumo), contexto.Result.Catalogos!.NombreAlmacen(i.AlmacenId));
            })
            .ToList();
    }

    public async Task<OpcionesActividad> ObtenerOpcionesAsync(CancellationToken cancellationToken = default)
    {
        var contexto = ContextoActividades.CargarAsync(api, conInventario: false, cancellationToken);
        var usuarios = api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);
        await Task.WhenAll(contexto, usuarios);
        var c = contexto.Result;

        // Solo cultivos donde se puede trabajar: el backend rechaza actividades en cultivos finalizados o cancelados.
        var cultivos = c.Cultivos.Where(CultivoAbierto).ToList();
        return new OpcionesActividad(
            c.Lotes.Select(l => l.Nombre ?? string.Empty).Where(n => n.Length > 0).Distinct().ToList(),
            ["Sin sublote", .. c.Sublotes.Select(s => s.Nombre ?? string.Empty).Where(n => n.Length > 0).Distinct()],
            cultivos.Select(x => x.NombreCultivo ?? string.Empty).Where(n => n.Length > 0).Distinct().ToList(),
            usuarios.Result.Where(UsuarioActivo).Select(NombreUsuario).Where(n => n.Length > 0).Distinct().ToList());
    }

    // ── Escritura ──

    public async Task<Actividad> RegistrarAsync(Actividad actividad, DetalleActividad detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        ArgumentNullException.ThrowIfNull(detalle);

        var contexto = await ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
        var usuarios = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);

        var cultivoId = ResolverCultivo(actividad, contexto);
        var responsables = detalle.Responsables
            .Where(r => !string.IsNullOrWhiteSpace(r.Nombre) && r.Nombre != "Sin asignar")
            .Select(r => new ResponsableRequestDto(ResolverUsuario(r.Nombre, usuarios), Math.Max(0, r.Horas), Math.Max(0, r.Tarifa)))
            .ToList();
        var insumos = detalle.Insumos
            .Where(i => i.Reservado > 0)
            .Select(i => new ReservaInsumoRequestDto(ResolverInsumo(i.Nombre, contexto, herramienta: false), i.Reservado))
            .ToList();
        var herramientas = detalle.Herramientas.Where(h => h.Unidades > 0).Select(h =>
        {
            if (h.Unidades > 1)
            {
                throw new ServicioDatosException(ErroresDatos.Invalido(
                    $"El servidor asigna una sola unidad de «{h.Nombre}» por actividad. Reserva 1 unidad."));
            }

            return h.Horas > 0
                ? new ReservaHerramientaRequestDto(ResolverInsumo(h.Nombre, contexto, herramienta: true), h.Horas)
                : throw new ServicioDatosException(ErroresDatos.Invalido($"Indica las horas estimadas de uso de «{h.Nombre}»."));
        }).ToList();

        var cuerpo = new CrearActividadRequestDto(
            actividad.Nombre.Trim(),
            actividad.Tipo,
            string.IsNullOrWhiteSpace(actividad.Subtipo) ? null : actividad.Subtipo.Trim(),
            cultivoId,
            TextoFecha(actividad.Fecha, actividad.Hora),
            string.IsNullOrWhiteSpace(actividad.Descripcion) ? null : actividad.Descripcion.Trim(),
            // Una actividad registrada como completada se crea pendiente y se completa: así descuenta el inventario.
            actividad.Estado == EstadoActividad.EnProgreso ? EstadoEnProgreso : EstadoPendiente,
            detalle.Plantas > 0 ? detalle.Plantas : null,
            responsables.Count > 0 ? responsables : null,
            insumos.Count > 0 ? insumos : null,
            herramientas.Count > 0 ? herramientas : null);

        var creada = await api.PostAsync<ActividadApiDto>(ApiEndpoints.Actividades, cuerpo, cancellationToken);
        if (actividad.Estado == EstadoActividad.Completada && creada.Id is { } nuevoId)
        {
            creada = await api.PostAsync<ActividadApiDto>(
                ApiEndpoints.CompletarActividad(nuevoId), new CompletarActividadRequestDto(null, "Registrada como completada"), cancellationToken);
        }

        return Mapear(creada, contexto);
    }

    public async Task GuardarActividadAsync(Actividad actividad, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        await api.PatchAsync<ActividadApiDto>(
            ApiEndpoints.Actividad(actividad.Id),
            new ActualizarActividadRequestDto(
                Nombre: actividad.Nombre.Trim(),
                Tipo: actividad.Tipo,
                Subtipo: actividad.Subtipo,
                Descripcion: actividad.Descripcion,
                Fecha: TextoFecha(actividad.Fecha, actividad.Hora)),
            cancellationToken);
    }

    /// <summary>
    /// Envía lo que cambió respecto al último detalle leído: horas y tarifa (responsables), servicios nuevos y uso real
    /// (pendiente hasta completar). Reservas nuevas de insumos o herramientas se rechazan: el backend solo reserva al registrar.
    /// </summary>
    public async Task GuardarDetalleAsync(string id, DetalleActividad detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        (DetalleActividad Detalle, ActividadApiDto Dto) leido;
        lock (_candado)
        {
            if (!_leidos.TryGetValue(id, out leido))
            {
                throw new ServicioDatosException(ErroresDatos.Invalido("Vuelve a abrir la actividad antes de guardar los cambios."));
            }
        }

        var anterior = leido.Detalle;
        (int Insumos, int Herramientas) servidor;
        lock (_candado)
        {
            servidor = _delServidor.TryGetValue(id, out var conteo) ? conteo : (anterior.Insumos.Count, anterior.Herramientas.Count);
        }

        // Reservas añadidas después de registrar: el backend no las descuenta del disponible (insumos) ni admite 0 horas
        // (herramientas), así que se conservan en memoria sin enviarlas.
        var proveedores = detalle.Servicios
            .Select((s, i) => (Indice: i, s.Proveedor))
            .Where(p => !string.IsNullOrWhiteSpace(p.Proveedor) && p.Proveedor != SinProveedor)
            .ToDictionary(p => p.Indice, p => p.Proveedor.Trim());
        lock (_candado)
        {
            _sinGuardar[id] = new SinGuardar(
                detalle.Insumos.Skip(servidor.Insumos).ToList(), detalle.Herramientas.Skip(servidor.Herramientas).ToList(), proveedores);
        }

        // Uso real: se envía al completar (POST :id/completar), que es donde el backend descuenta el inventario.
        // Solo se anotan los insumos del servidor cuyo uso cambió: los demás se descuentan según lo reservado.
        var cambiados = detalle.Insumos.Take(servidor.Insumos).Zip(anterior.Insumos.Take(servidor.Insumos))
            .Where(p => Math.Abs(p.First.Usado - p.Second.Usado) > 1e-9).Select(p => p.First).ToList();
        if (cambiados.Count > 0)
        {
            var contexto = await ContextoActividades.CargarAsync(api, conInventario: true, cancellationToken);
            lock (_candado)
            {
                var pendiente = _usoPendiente.TryGetValue(id, out var previo) ? previo : _usoPendiente[id] = [];
                foreach (var insumo in cambiados)
                {
                    pendiente[ResolverInsumo(insumo.Nombre, contexto, herramienta: false)] = insumo.Usado;
                }
            }
        }

        // Horas y tarifa de mano de obra: se reparten entre los responsables reales.
        if (Math.Abs(detalle.Horas - anterior.Horas) > 1e-9 || detalle.TarifaHora != anterior.TarifaHora)
        {
            await api.PatchAsync<ActividadApiDto>(
                ApiEndpoints.Actividad(id),
                new ActualizarActividadRequestDto(
                    Responsables: RepartirHoras(leido.Dto.Responsables ?? [], detalle.Horas, detalle.TarifaHora),
                    Motivo: "Horas y tarifa de mano de obra modificadas"),
                cancellationToken);
        }

        var serviciosPrevios = anterior.Servicios.Where(ServicioReal).ToList();
        foreach (var servicio in detalle.Servicios.Where(ServicioReal).Skip(serviciosPrevios.Count))
        {
            await api.PostAsync<JsonElement>(
                ApiEndpoints.ServiciosDeActividad(id),
                new RegistrarServicioRequestDto(servicio.Nombre.Trim(), servicio.Horas, servicio.PrecioHora),
                cancellationToken);
        }

        lock (_candado)
        {
            _leidos[id] = (detalle, leido.Dto);
        }
    }

    public async Task CambiarEstadoAsync(string id, EstadoActividad estado, string motivo, CancellationToken cancellationToken = default)
    {
        var actual = await api.GetAsync<ActividadApiDto>(ApiEndpoints.Actividad(id), cancellationToken);
        var estadoActual = LeerEstado(actual.Estado);
        if (estadoActual == estado)
        {
            return;
        }

        if (estadoActual == EstadoActividad.Completada)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido(
                "Una actividad completada no se puede reabrir: el inventario usado ya se descontó."));
        }

        var textoMotivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (estado == EstadoActividad.Completada)
        {
            Dictionary<int, double>? pendiente;
            lock (_candado)
            {
                _usoPendiente.TryGetValue(id, out pendiente);
            }

            await api.PostAsync<ActividadApiDto>(
                ApiEndpoints.CompletarActividad(id),
                new CompletarActividadRequestDto(pendiente?.Select(p => new UsoInsumoRequestDto(p.Key, p.Value)).ToList(), textoMotivo),
                cancellationToken);
            lock (_candado)
            {
                _usoPendiente.Remove(id);
                if (_sinGuardar.TryGetValue(id, out var locales))
                {
                    // Al completar, las reservas que solo estaban en memoria se dan por liberadas.
                    _sinGuardar[id] = locales with { Insumos = [], Herramientas = [] };
                }
            }

            return;
        }

        await api.PatchAsync<ActividadApiDto>(
            ApiEndpoints.Actividad(id),
            new ActualizarActividadRequestDto(Estado: CodigoEstado(estado), Motivo: textoMotivo),
            cancellationToken);
    }

    public async Task AgregarEvidenciaAsync(string id, string rutaImagen, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaImagen);
        var tipo = Path.GetExtension(rutaImagen).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "jpeg",
            ".png" => "png",
            ".webp" => "webp",
            _ => throw new ServicioDatosException(ErroresDatos.Invalido("La fotografía debe ser JPG, PNG o WEBP.")),
        };

        var bytes = await File.ReadAllBytesAsync(rutaImagen, cancellationToken);
        if (bytes.Length > TamanoMaximoImagen)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("La fotografía supera 450 KB, el máximo que acepta el servidor."));
        }

        await api.PostAsync<JsonElement>(
            ApiEndpoints.EvidenciasDeActividad(id),
            new CrearEvidenciaRequestDto(Path.GetFileName(rutaImagen), [$"data:image/{tipo};base64,{Convert.ToBase64String(bytes)}"]),
            cancellationToken);
    }

    // ── Conversión ──

    internal const string EstadoPendiente = "pendiente";
    internal const string EstadoEnProgreso = "en_progreso";
    internal const string EstadoCompletada = "completada";

    /// <summary>~450 KB: el backend limita cada imagen a 600.000 caracteres en base64.</summary>
    internal const int TamanoMaximoImagen = 450_000;

    /// <summary>El backend no guarda el proveedor de un servicio.</summary>
    internal const string SinProveedor = "—";

    internal static EstadoActividad LeerEstado(string? estado) =>
        (estado ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '_') switch
        {
            EstadoCompletada or "completado" or "finalizada" => EstadoActividad.Completada,
            EstadoEnProgreso or "en_proceso" or "en_curso" => EstadoActividad.EnProgreso,
            _ => EstadoActividad.Pendiente,
        };

    internal static string CodigoEstado(EstadoActividad estado) => estado switch
    {
        EstadoActividad.Completada => EstadoCompletada,
        EstadoActividad.EnProgreso => EstadoEnProgreso,
        _ => EstadoPendiente,
    };

    /// <summary>La API devuelve la fecha en UTC; el escritorio la muestra en la hora local.</summary>
    internal static (DateOnly Fecha, TimeOnly Hora) FechaLocal(DateTimeOffset? fecha)
    {
        var local = (fecha ?? DateTimeOffset.MinValue).ToLocalTime().DateTime;
        return (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local));
    }

    /// <summary>Fecha y hora local sin zona: el backend (Node con la misma zona horaria) la guarda tal cual.</summary>
    internal static string TextoFecha(DateOnly fecha, TimeOnly hora) =>
        fecha.ToDateTime(hora).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

    private static Actividad Mapear(ActividadApiDto dto, ContextoActividades c)
    {
        var (fecha, hora) = FechaLocal(dto.Fecha);
        var lote = c.Lotes.FirstOrDefault(l => l.Id == dto.LoteId);
        var unidad = c.Unidades.FirstOrDefault(u => u.Id == lote?.UnidadProductivaId);
        var cultivo = c.Cultivos.FirstOrDefault(x => x.Id == dto.CultivoId);
        return new Actividad(
            dto.Id ?? string.Empty,
            dto.Nombre ?? string.Empty,
            unidad?.Id ?? string.Empty,
            unidad?.Nombre ?? string.Empty,
            lote?.Nombre ?? string.Empty,
            cultivo?.NombreCultivo ?? string.Empty,
            dto.Tipo ?? string.Empty,
            string.IsNullOrWhiteSpace(dto.Subtipo) ? "General" : dto.Subtipo,
            fecha,
            hora,
            dto.Responsables?.FirstOrDefault()?.Nombre?.Trim() is { Length: > 0 } responsable ? responsable : "Sin asignar",
            dto.Descripcion ?? string.Empty,
            (dto.ReservasInsumos ?? []).Select(r => c.NombreInsumo(r.InsumoId)).ToList(),
            (dto.Herramientas ?? []).Select(h => c.NombreInsumo(h.InsumoId)).ToList(),
            0,
            LeerEstado(dto.Estado),
            dto.Costos?.Total ?? 0,
            dto.LoteId,
            dto.SubLoteId,
            dto.CultivoId,
            dto.Prioridad);
    }

    private static DetalleActividad MapearDetalle(ActividadApiDto dto, IReadOnlyList<EvidenciaApiDto> evidencias, ContextoActividades c)
    {
        var completada = LeerEstado(dto.Estado) == EstadoActividad.Completada;
        var usos = dto.UsosInsumos ?? [];
        var insumos = (dto.ReservasInsumos ?? []).Select(r =>
        {
            var insumo = c.Insumo(r.InsumoId);
            var usado = usos.Where(u => u.InsumoId == r.InsumoId).Sum(u => u.Cantidad);
            var disponible = Math.Max(0, (insumo?.StockUso ?? 0) - (insumo?.StockReservado ?? 0));
            return new InsumoActividad(
                insumo?.Nombre ?? $"Insumo {r.InsumoId}", r.Cantidad, completada ? usado : 0, insumo?.UnidadUso ?? string.Empty,
                insumo?.PrecioUnitarioUso ?? 0, c.Catalogos?.NombreAlmacen(insumo?.AlmacenId) ?? string.Empty, disponible);
        }).ToList();

        var usosHerramientas = dto.UsosHerramientas ?? [];
        var herramientas = (dto.Herramientas ?? []).Select(h =>
        {
            var herramienta = c.Insumo(h.InsumoId);
            var uso = usosHerramientas.FirstOrDefault(u => u.InsumoId == h.InsumoId);
            var horas = uso?.Horas ?? h.HorasEstimadas;
            return new HerramientaActividad(
                herramienta?.Nombre ?? $"Herramienta {h.InsumoId}", TipoHerramienta(herramienta?.TipoInsumo), horas,
                uso is { Horas: > 0 } ? Math.Round(uso.Depreciacion / (decimal)uso.Horas, 2) : 0, 1,
                c.Catalogos?.NombreAlmacen(herramienta?.AlmacenId) ?? string.Empty);
        }).ToList();

        var responsables = (dto.Responsables ?? []).Select((r, i) => new ResponsableActividad(
            r.Nombre?.Trim() ?? $"Usuario {r.UsuarioId}", r.Horas, r.PrecioHora, i == 0 ? "Responsable principal" : "Personal de apoyo")).ToList();
        var servicios = (dto.Servicios ?? []).Select(s => new ServicioActividad(s.Nombre ?? string.Empty, SinProveedor, s.Horas, s.PrecioHora)).ToList();
        var vacio = DetalleActividad.Vacio(responsables.FirstOrDefault()?.Nombre ?? "Sin asignar");
        var costos = dto.Costos;

        return vacio with
        {
            Horas = dto.HorasActividad ?? responsables.Sum(r => r.Horas),
            Plantas = dto.CantidadPlantas ?? 0,
            TarifaHora = dto.PrecioHoraActividad ?? 0,
            MotivoCambio = dto.UltimoMotivo ?? string.Empty,
            Responsables = responsables.Count > 0 ? responsables : vacio.Responsables,
            Costos = new CostosActividad(costos?.ManoObra ?? 0, costos?.Insumos ?? 0, costos?.Servicios ?? 0, costos?.Depreciacion ?? 0),
            Insumos = insumos,
            Herramientas = herramientas,
            Servicios = servicios.Count > 0 ? servicios : vacio.Servicios,
            EvidenciasCargadas = evidencias.Select(e => e.Descripcion ?? "Evidencia").ToList(),
            Historial = Historial(dto),
        };
    }

    private static IReadOnlyList<CambioActividad> Historial(ActividadApiDto dto)
    {
        var entradas = (dto.Historial ?? [])
            .OrderByDescending(h => h.Fecha)
            .Select(h => new CambioActividad(
                TituloCambio(h.Cambios),
                DescripcionCambio(h.Cambios),
                h.Motivo?.Trim() ?? string.Empty,
                h.Usuario?.Trim() is { Length: > 0 } usuario ? usuario : "Usuario",
                (h.Fecha ?? DateTimeOffset.MinValue).ToLocalTime().DateTime))
            .ToList();

        if (dto.CreatedAt is { } creada)
        {
            entradas.Add(new CambioActividad(
                "Actividad programada", "Se registró la actividad en el servidor.", "Programación inicial", string.Empty, creada.ToLocalTime().DateTime));
        }

        return entradas;
    }

    private static string TituloCambio(Dictionary<string, JsonElement>? cambios)
    {
        if (cambios is null)
        {
            return "Actividad actualizada";
        }

        if (cambios.TryGetValue("estado", out var estado) && estado.ValueKind == JsonValueKind.Object
            && estado.TryGetProperty("despues", out var despues) && despues.ValueKind == JsonValueKind.String)
        {
            return $"Estado cambiado a {Texto(LeerEstado(despues.GetString()))}";
        }

        return cambios.ContainsKey("horasTrabajo") || cambios.ContainsKey("manoObra")
            ? "Horas y tarifa de mano de obra modificadas"
            : "Actividad actualizada";
    }

    private static string DescripcionCambio(Dictionary<string, JsonElement>? cambios)
    {
        if (cambios is null || cambios.Count == 0)
        {
            return "Sin detalle de cambios.";
        }

        var campos = cambios.Keys.Select(k => k switch
        {
            "estado" => "estado",
            "horasTrabajo" => "horas de trabajo",
            "manoObra" => "mano de obra",
            "costoInsumos" => "costo de insumos",
            "depreciacion" => "depreciación",
            "cantidadPlantas" => "cantidad de plantas",
            "descripcion" => "descripción",
            _ => k,
        });
        return $"Cambió: {string.Join(", ", campos)}.";
    }

    private static string Texto(EstadoActividad estado) => estado switch
    {
        EstadoActividad.Completada => "Completada",
        EstadoActividad.EnProgreso => "En progreso",
        _ => "Pendiente",
    };

    private static InsumoActividad AplicarPendiente(InsumoActividad insumo, Dictionary<int, double> pendiente, ContextoActividades c)
    {
        var id = c.Insumos.FirstOrDefault(i => i.Nombre == insumo.Nombre && !EsHerramienta(i))?.Id;
        return id is not null && int.TryParse(id, CultureInfo.InvariantCulture, out var numero) && pendiente.TryGetValue(numero, out var usado)
            ? insumo with { Usado = usado }
            : insumo;
    }

    /// <summary>Reparte las horas totales en proporción a las de cada responsable y aplica la misma tarifa a todos.</summary>
    internal static IReadOnlyList<ResponsableRequestDto> RepartirHoras(IReadOnlyList<ResponsableVistaDto> responsables, double horas, decimal tarifa)
    {
        if (responsables.Count == 0)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido(
                "La actividad no tiene responsables registrados en el servidor; sin ellos no se pueden guardar horas ni tarifa."));
        }

        var total = responsables.Sum(r => r.Horas);
        return responsables.Select(r => new ResponsableRequestDto(
            r.UsuarioId,
            Math.Round(total > 0 ? horas * r.Horas / total : horas / responsables.Count, 2),
            tarifa)).ToList();
    }

    private static bool ServicioReal(ServicioActividad servicio) =>
        !string.IsNullOrWhiteSpace(servicio.Nombre) && servicio.Nombre != "Sin servicio asociado";

    private static int ResolverCultivo(Actividad actividad, ContextoActividades c)
    {
        if (InsumoMapper.EsId(actividad.CultivoId))
        {
            return int.Parse(actividad.CultivoId!, CultureInfo.InvariantCulture);
        }

        var candidatos = c.Cultivos
            .Where(x => string.Equals(x.NombreCultivo?.Trim(), actividad.Cultivo.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        var enLote = candidatos
            .Where(x => string.Equals(c.Lotes.FirstOrDefault(l => l.Id == x.LoteId)?.Nombre?.Trim(), actividad.Lote.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        var elegido = (enLote.Count > 0 ? enLote : candidatos).OrderByDescending(CultivoAbierto).FirstOrDefault();
        return elegido?.Id is { } id && int.TryParse(id, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido(
                $"El cultivo «{actividad.Cultivo}» no está registrado en el servidor. Regístralo primero en Unidades productivas."));
    }

    internal static int ResolverUsuario(string nombre, IReadOnlyList<UsuarioGestionDto> usuarios)
    {
        var usuario = usuarios.Where(UsuarioActivo).FirstOrDefault(u => string.Equals(NombreUsuario(u), nombre.Trim(), StringComparison.CurrentCultureIgnoreCase));
        return usuario?.Id is { } id && int.TryParse(id, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido($"«{nombre}» no es un usuario activo registrado en el servidor."));
    }

    private static int ResolverInsumo(string nombre, ContextoActividades c, bool herramienta)
    {
        var insumo = c.Insumos.FirstOrDefault(i => EsHerramienta(i) == herramienta
            && string.Equals(i.Nombre?.Trim(), nombre.Trim(), StringComparison.CurrentCultureIgnoreCase));
        return insumo?.Id is { } id && int.TryParse(id, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido($"«{nombre}» no está registrado en el inventario del servidor."));
    }

    internal static string NombreUsuario(UsuarioGestionDto u) => $"{u.Nombre?.Trim()} {u.Apellido?.Trim()}".Trim();

    private static bool UsuarioActivo(UsuarioGestionDto u) => !string.Equals(u.Estado, "inactivo", StringComparison.OrdinalIgnoreCase);

    private static bool CultivoAbierto(CultivoApiDto c) =>
        (c.Estado ?? string.Empty).Trim().ToLowerInvariant() is not ("finalizado" or "cancelado");

    private static bool EsHerramienta(InsumoApiDto i) => TiposHerramienta.Contains((i.TipoInsumo ?? string.Empty).ToUpperInvariant());

    private static bool Activo(InsumoApiDto i) =>
        (i.Estado ?? "ACTIVO").ToUpperInvariant() is "ACTIVO" or "AGOTADO" or "MANTENIMIENTO" && !string.IsNullOrEmpty(i.Id);

    private static string TipoHerramienta(string? tipo) =>
        string.Equals(tipo, "MAQUINARIA", StringComparison.OrdinalIgnoreCase) ? "Maquinaria" : "Herramienta";
}

/// <summary>Listas del servidor que dan nombre a los identificadores de una actividad.</summary>
internal sealed class ContextoActividades
{
    public required IReadOnlyList<UnidadProductivaDto> Unidades { get; init; }

    public required IReadOnlyList<LoteApiDto> Lotes { get; init; }

    public required IReadOnlyList<SubloteApiDto> Sublotes { get; init; }

    public required IReadOnlyList<CultivoApiDto> Cultivos { get; init; }

    public IReadOnlyList<InsumoApiDto> Insumos { get; init; } = [];

    public CatalogosApi? Catalogos { get; init; }

    public InsumoApiDto? Insumo(string? id) => Insumos.FirstOrDefault(i => i.Id == id);

    public string NombreInsumo(string? id) => Insumo(id)?.Nombre ?? $"Insumo {id}";

    public static async Task<ContextoActividades> CargarAsync(IApiClient api, bool conInventario, CancellationToken cancellationToken)
    {
        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var sublotes = api.GetAsync<List<SubloteApiDto>>(ApiEndpoints.Sublotes, cancellationToken);
        var cultivos = api.GetAsync<List<CultivoApiDto>>(ApiEndpoints.Cultivos, cancellationToken);
        Task<List<InsumoApiDto>>? insumos = null;
        Task<CatalogosApi>? catalogos = null;
        if (conInventario)
        {
            insumos = api.GetAsync<List<InsumoApiDto>>(ApiEndpoints.Insumos, cancellationToken);
            catalogos = CatalogosApi.CargarAsync(api, cancellationToken);
        }

        await Task.WhenAll(new Task[] { unidades, lotes, sublotes, cultivos, insumos ?? Task.CompletedTask, catalogos ?? Task.CompletedTask });
        return new ContextoActividades
        {
            Unidades = unidades.Result,
            Lotes = lotes.Result,
            Sublotes = sublotes.Result,
            Cultivos = cultivos.Result,
            Insumos = insumos?.Result ?? [],
            Catalogos = catalogos?.Result,
        };
    }
}
