using System.Globalization;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Common;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Activities;

/// <summary>
/// Calendario de tareas con datos reales (AC5). Muestra dos clases de tareas, con el mismo diseño del prototipo:
/// <list type="bullet">
/// <item>Las actividades (GET /actividades): fecha, unidad, responsable principal, estado y prioridad. Editarlas desde el
/// calendario cambia la actividad (PATCH /actividades/:id); «Completada» usa POST /actividades/:id/completar, igual que
/// la pantalla Actividades, para descontar el inventario. Eliminar llama a DELETE /actividades/:id, que el backend solo
/// acepta en actividades pendientes sin insumos usados, servicios ni cosechas.</item>
/// <item>Las tareas creadas en el calendario (/tareas-calendario): no tienen cultivo, así que no son actividades. Su id
/// lleva el prefijo <see cref="PrefijoCalendario"/>.</item>
/// </list>
/// Ver docs/api/actividades.md.
/// </summary>
public sealed class ApiTareasService(IActividadesService actividades, IApiClient api, TimeProvider? reloj = null) : ITareasService
{
    /// <summary>Distingue las tareas del calendario de las actividades (cuyo id es solo el número).</summary>
    internal const string PrefijoCalendario = "tc-";

    private const string SinAsignar = "Sin asignar";

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    private readonly Lock _candado = new();

    /// <summary>
    /// Tareas creadas en esta sesión, de la más nueva a la más vieja: el prototipo las muestra primero. Solo cambia el
    /// orden de la lista; los datos están en el servidor.
    /// </summary>
    private readonly List<string> _creadasEnSesion = [];

    public IReadOnlyList<string> Unidades { get; private set; } = [];

    public IReadOnlyList<string> Responsables { get; private set; } = [];

    public async Task<IReadOnlyList<Tarea>> ObtenerTareasAsync(CancellationToken cancellationToken = default)
    {
        var hoy = DateOnly.FromDateTime(_reloj.GetLocalNow().DateTime);
        var deActividades = actividades.ObtenerActividadesAsync(cancellationToken);
        var delCalendario = api.GetAsync<List<TareaCalendarioApiDto>>(ApiEndpoints.TareasCalendario, cancellationToken);
        await Task.WhenAll(deActividades, delCalendario);

        var tareas = deActividades.Result
            .Select(a => new Tarea(
                a.Id,
                a.Nombre,
                a.Descripcion,
                string.IsNullOrEmpty(a.Unidad) ? a.Lote : a.Unidad,
                a.Responsable,
                a.Fecha,
                a.Hora,
                LeerPrioridad(a.Prioridad),
                Estado(a, hoy)))
            .Concat(delCalendario.Result.Where(t => !string.IsNullOrEmpty(t.Id)).Select(Mapear))
            .OrderBy(t => t.Fecha).ThenBy(t => t.Hora)
            .ToList();

        lock (_candado)
        {
            var nuevas = _creadasEnSesion.Select(id => tareas.Find(t => t.Id == id)).OfType<Tarea>().ToList();
            tareas = [.. nuevas, .. tareas.Where(t => !_creadasEnSesion.Contains(t.Id))];
        }

        Unidades = ["Todas", .. tareas.Select(t => t.Unidad).Where(u => u.Length > 0).Distinct()];
        Responsables = [.. tareas.Select(t => t.Responsable).Where(r => r.Length > 0).Distinct()];
        return tareas;
    }

    public async Task<Tarea> GuardarTareaAsync(Tarea tarea, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tarea);
        if (string.IsNullOrEmpty(tarea.Id))
        {
            var creada = await api.PostAsync<TareaCalendarioApiDto>(ApiEndpoints.TareasCalendario, Cuerpo(tarea), cancellationToken);
            var nueva = Mapear(creada);
            lock (_candado)
            {
                _creadasEnSesion.Insert(0, nueva.Id);
            }

            return nueva;
        }

        if (IdCalendario(tarea.Id) is { } idCalendario)
        {
            var editada = await api.PatchAsync<TareaCalendarioApiDto>(
                ApiEndpoints.TareaCalendario(idCalendario), Cuerpo(tarea), cancellationToken);
            return Mapear(editada);
        }

        await GuardarEnActividadAsync(tarea, cancellationToken);
        return tarea;
    }

    public async Task EliminarTareaAsync(string tareaId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(tareaId);
        var ruta = IdCalendario(tareaId) is { } idCalendario
            ? ApiEndpoints.TareaCalendario(idCalendario)
            : ApiEndpoints.EliminarActividad(tareaId);
        await api.EnviarAsync(HttpMethod.Delete, ruta, cancellationToken: cancellationToken);
        lock (_candado)
        {
            _creadasEnSesion.Remove(tareaId);
        }
    }

    /// <summary>
    /// Envía a la actividad solo lo que cambió en el formulario. El responsable elegido pasa a ser el principal y conserva
    /// las horas y la tarifa del anterior. «Vencida» no es un estado de la actividad: se calcula con la fecha.
    /// </summary>
    private async Task GuardarEnActividadAsync(Tarea tarea, CancellationToken cancellationToken)
    {
        var actual = await api.GetAsync<ActividadApiDto>(ApiEndpoints.Actividad(tarea.Id), cancellationToken);
        var (fecha, hora) = ApiActividadesService.FechaLocal(actual.Fecha);
        var estadoActual = ApiActividadesService.LeerEstado(actual.Estado);

        var nombre = tarea.Titulo.Trim();
        var descripcion = tarea.Descripcion.Trim();
        var prioridad = CodigoPrioridad(tarea.Prioridad);
        var cambiaFecha = fecha != tarea.Fecha || hora.ToString("HH:mm", CultureInfo.InvariantCulture) != tarea.Hora.ToString("HH:mm", CultureInfo.InvariantCulture);

        if (estadoActual == EstadoActividad.Completada && tarea.Estado is EstadoTarea.Pendiente or EstadoTarea.EnProgreso)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido(
                "Una actividad completada no se puede reabrir: el inventario usado ya se descontó."));
        }

        // Pendiente ↔ en progreso se cambia con PATCH; completar va aparte (descuenta inventario).
        string? estado = tarea.Estado switch
        {
            EstadoTarea.Pendiente when estadoActual == EstadoActividad.EnProgreso => ApiActividadesService.EstadoPendiente,
            EstadoTarea.EnProgreso when estadoActual == EstadoActividad.Pendiente => ApiActividadesService.EstadoEnProgreso,
            _ => null,
        };

        var cuerpo = new ActualizarActividadRequestDto(
            Nombre: nombre != (actual.Nombre ?? string.Empty).Trim() ? nombre : null,
            Descripcion: descripcion != (actual.Descripcion ?? string.Empty).Trim() ? descripcion : null,
            Estado: estado,
            Fecha: cambiaFecha ? ApiActividadesService.TextoFecha(tarea.Fecha, tarea.Hora) : null,
            Responsables: await ResponsablesAsync(tarea.Responsable, actual.Responsables ?? [], cancellationToken),
            Motivo: "Editada desde el calendario",
            Prioridad: prioridad != (actual.Prioridad ?? CodigoPrioridad(PrioridadTareaCalendario.Media)) ? prioridad : null);

        if (cuerpo with { Motivo = null } != new ActualizarActividadRequestDto())
        {
            await api.PatchAsync<ActividadApiDto>(ApiEndpoints.Actividad(tarea.Id), cuerpo, cancellationToken);
        }

        if (tarea.Estado == EstadoTarea.Completada && estadoActual != EstadoActividad.Completada)
        {
            await actividades.CambiarEstadoAsync(tarea.Id, EstadoActividad.Completada, "Completada desde el calendario", cancellationToken);
        }
    }

    /// <summary>Nueva lista de responsables si cambió el principal; null si no hay que tocarla.</summary>
    private async Task<IReadOnlyList<ResponsableRequestDto>?> ResponsablesAsync(
        string elegido, IReadOnlyList<ResponsableVistaDto> actuales, CancellationToken cancellationToken)
    {
        var nombre = elegido.Trim();
        var principal = actuales.Count > 0 ? actuales[0] : null;
        if (nombre.Length == 0 || nombre == SinAsignar
            || string.Equals(principal?.Nombre?.Trim(), nombre, StringComparison.CurrentCultureIgnoreCase))
        {
            return null;
        }

        var usuarios = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);
        var usuarioId = ApiActividadesService.ResolverUsuario(nombre, usuarios);
        return
        [
            new ResponsableRequestDto(usuarioId, principal?.Horas ?? 0, principal?.PrecioHora ?? 0),
            .. actuales.Skip(1).Where(r => r.UsuarioId != usuarioId).Select(r => new ResponsableRequestDto(r.UsuarioId, r.Horas, r.PrecioHora)),
        ];
    }

    // ── Conversión (interna para las pruebas) ──

    internal static string? IdCalendario(string id) =>
        id.StartsWith(PrefijoCalendario, StringComparison.Ordinal) ? id[PrefijoCalendario.Length..] : null;

    internal static Tarea Mapear(TareaCalendarioApiDto dto) => new(
        PrefijoCalendario + dto.Id,
        dto.Titulo ?? string.Empty,
        dto.Descripcion ?? string.Empty,
        dto.Unidad ?? string.Empty,
        dto.Responsable ?? string.Empty,
        dto.Fecha is { Length: >= 10 } f && DateOnly.TryParseExact(f[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : DateOnly.MinValue,
        TimeOnly.TryParseExact(dto.Hora, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora) ? hora : TimeOnly.MinValue,
        LeerPrioridad(dto.Prioridad),
        dto.Estado switch
        {
            "en_progreso" => EstadoTarea.EnProgreso,
            "completada" => EstadoTarea.Completada,
            "vencida" => EstadoTarea.Vencida,
            _ => EstadoTarea.Pendiente,
        });

    internal static GuardarTareaCalendarioRequestDto Cuerpo(Tarea tarea) => new(
        tarea.Titulo.Trim(),
        tarea.Descripcion.Trim(),
        tarea.Unidad.Trim(),
        tarea.Responsable.Trim(),
        tarea.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        tarea.Hora.ToString("HH:mm", CultureInfo.InvariantCulture),
        CodigoPrioridad(tarea.Prioridad),
        tarea.Estado switch
        {
            EstadoTarea.EnProgreso => "en_progreso",
            EstadoTarea.Completada => "completada",
            EstadoTarea.Vencida => "vencida",
            _ => "pendiente",
        });

    /// <summary>Sin prioridad guardada (actividades anteriores a AC5) se muestra media, como antes.</summary>
    internal static PrioridadTareaCalendario LeerPrioridad(string? codigo) => codigo switch
    {
        "baja" => PrioridadTareaCalendario.Baja,
        "alta" => PrioridadTareaCalendario.Alta,
        _ => PrioridadTareaCalendario.Media,
    };

    internal static string CodigoPrioridad(PrioridadTareaCalendario prioridad) => prioridad switch
    {
        PrioridadTareaCalendario.Baja => "baja",
        PrioridadTareaCalendario.Alta => "alta",
        _ => "media",
    };

    /// <summary>Una actividad sin terminar cuya fecha ya pasó se muestra como vencida.</summary>
    internal static EstadoTarea Estado(Actividad actividad, DateOnly hoy) => actividad.Estado switch
    {
        EstadoActividad.Completada => EstadoTarea.Completada,
        EstadoActividad.EnProgreso => EstadoTarea.EnProgreso,
        _ when actividad.Fecha < hoy => EstadoTarea.Vencida,
        _ => EstadoTarea.Pendiente,
    };
}
