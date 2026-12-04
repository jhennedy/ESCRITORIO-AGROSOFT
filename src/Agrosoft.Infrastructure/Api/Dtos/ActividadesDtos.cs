using System.Text.Json;
using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs del módulo Actividades del backend NestJS. Contrato verificado contra:
// - produccion/actividad: ActividadController, CrearActividadDto, ActualizarActividadDto, CompletarActividadDto,
//   RegistrarServicioDto y armarVista() (la vista que devuelven GET /actividades, GET /actividades/:id, POST, PATCH y
//   POST :id/completar: la actividad con responsables, reservas, herramientas, usos, servicios, historial y costos).
// - actividades_detalles/actividades_evidencias: CrearActividadEvidenciaDto (imágenes en data URL base64).
// El estado es texto libre en el backend; se usan "pendiente", "en_progreso" y "completada". Ver docs/api/actividades.md.

/// <summary>Actividad tal como la devuelve armarVista().</summary>
public sealed record ActividadApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("subtipo")] string? Subtipo,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("subLoteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubLoteId,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("horasActividad")] double? HorasActividad,
    [property: JsonPropertyName("precioHoraActividad")] decimal? PrecioHoraActividad,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("cantidadPlantas")] int? CantidadPlantas,
    [property: JsonPropertyName("createdAt")] DateTimeOffset? CreatedAt,
    [property: JsonPropertyName("responsables")] List<ResponsableVistaDto>? Responsables,
    [property: JsonPropertyName("reservasInsumos")] List<ReservaVistaDto>? ReservasInsumos,
    [property: JsonPropertyName("herramientas")] List<HerramientaVistaDto>? Herramientas,
    [property: JsonPropertyName("usosInsumos")] List<UsoInsumoVistaDto>? UsosInsumos,
    [property: JsonPropertyName("usosHerramientas")] List<UsoHerramientaVistaDto>? UsosHerramientas,
    [property: JsonPropertyName("servicios")] List<ServicioVistaDto>? Servicios,
    [property: JsonPropertyName("historial")] List<HistorialVistaDto>? Historial,
    [property: JsonPropertyName("costos")] CostosVistaDto? Costos,
    [property: JsonPropertyName("ultimoMotivo")] string? UltimoMotivo,
    [property: JsonPropertyName("prioridad")] string? Prioridad = null);

public sealed record ResponsableVistaDto(
    [property: JsonPropertyName("usuarioId")] int UsuarioId,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("horas")] double Horas,
    [property: JsonPropertyName("precioHora")] decimal PrecioHora,
    [property: JsonPropertyName("costo")] decimal Costo);

public sealed record ReservaVistaDto(
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("cantidad")] double Cantidad);

public sealed record HerramientaVistaDto(
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("horasEstimadas")] double HorasEstimadas);

public sealed record UsoInsumoVistaDto(
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("cantidad")] double Cantidad,
    [property: JsonPropertyName("costo")] decimal Costo);

public sealed record UsoHerramientaVistaDto(
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("horas")] double Horas,
    [property: JsonPropertyName("depreciacion")] decimal Depreciacion);

public sealed record ServicioVistaDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("horas")] double Horas,
    [property: JsonPropertyName("precioHora")] decimal PrecioHora,
    [property: JsonPropertyName("costo")] decimal Costo);

public sealed record HistorialVistaDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("usuario")] string? Usuario,
    [property: JsonPropertyName("motivo")] string? Motivo,
    [property: JsonPropertyName("cambios")] Dictionary<string, JsonElement>? Cambios);

public sealed record CostosVistaDto(
    [property: JsonPropertyName("manoObra")] decimal ManoObra,
    [property: JsonPropertyName("insumos")] decimal Insumos,
    [property: JsonPropertyName("servicios")] decimal Servicios,
    [property: JsonPropertyName("depreciacion")] decimal Depreciacion,
    [property: JsonPropertyName("total")] decimal Total);

/// <summary>Responsable con sus horas y precio por hora (ResponsableActividadDto).</summary>
public sealed record ResponsableRequestDto(
    [property: JsonPropertyName("usuarioId")] int UsuarioId,
    [property: JsonPropertyName("horas")] double Horas,
    [property: JsonPropertyName("precioHora")] decimal PrecioHora);

/// <summary>Insumo a reservar, en la unidad de uso (ReservaInsumoDto).</summary>
public sealed record ReservaInsumoRequestDto(
    [property: JsonPropertyName("insumoId")] int InsumoId,
    [property: JsonPropertyName("cantidad")] double Cantidad);

/// <summary>Herramienta que queda ocupada (ReservaHerramientaDto).</summary>
public sealed record ReservaHerramientaRequestDto(
    [property: JsonPropertyName("insumoId")] int InsumoId,
    [property: JsonPropertyName("horasEstimadas")] double HorasEstimadas);

/// <summary>Cuerpo de POST /actividades. Los nulos no se envían; lote y sublote los toma el backend del cultivo.</summary>
public sealed record CrearActividadRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("subtipo")] string? Subtipo,
    [property: JsonPropertyName("cultivoId")] int CultivoId,
    [property: JsonPropertyName("fecha")] string Fecha,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("estado")] string Estado,
    [property: JsonPropertyName("cantidadPlantas")] int? CantidadPlantas,
    [property: JsonPropertyName("responsables")] IReadOnlyList<ResponsableRequestDto>? Responsables,
    [property: JsonPropertyName("insumos")] IReadOnlyList<ReservaInsumoRequestDto>? Insumos,
    [property: JsonPropertyName("herramientas")] IReadOnlyList<ReservaHerramientaRequestDto>? Herramientas);

/// <summary>Cuerpo de PATCH /actividades/:id (todo opcional; el backend solo registra en el historial lo que cambia).</summary>
public sealed record ActualizarActividadRequestDto(
    [property: JsonPropertyName("nombre")] string? Nombre = null,
    [property: JsonPropertyName("tipo")] string? Tipo = null,
    [property: JsonPropertyName("subtipo")] string? Subtipo = null,
    [property: JsonPropertyName("descripcion")] string? Descripcion = null,
    [property: JsonPropertyName("estado")] string? Estado = null,
    [property: JsonPropertyName("fecha")] string? Fecha = null,
    [property: JsonPropertyName("responsables")] IReadOnlyList<ResponsableRequestDto>? Responsables = null,
    [property: JsonPropertyName("motivo")] string? Motivo = null,
    [property: JsonPropertyName("prioridad")] string? Prioridad = null);

public sealed record UsoInsumoRequestDto(
    [property: JsonPropertyName("insumoId")] int InsumoId,
    [property: JsonPropertyName("cantidadUsada")] double CantidadUsada);

/// <summary>Cuerpo de POST /actividades/:id/completar. Lo no indicado se toma como usado según lo reservado.</summary>
public sealed record CompletarActividadRequestDto(
    [property: JsonPropertyName("insumos")] IReadOnlyList<UsoInsumoRequestDto>? Insumos,
    [property: JsonPropertyName("motivo")] string? Motivo);

/// <summary>Cuerpo de POST /actividades/:id/servicios (RegistrarServicioDto).</summary>
public sealed record RegistrarServicioRequestDto(
    [property: JsonPropertyName("nombreServicio")] string NombreServicio,
    [property: JsonPropertyName("horas")] double Horas,
    [property: JsonPropertyName("precioHora")] decimal PrecioHora);

/// <summary>Evidencia de una actividad (GET /actividades/:id/evidencias).</summary>
public sealed record EvidenciaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("actividadId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActividadId,
    [property: JsonPropertyName("descripcion")] string? Descripcion);

/// <summary>Cuerpo de POST /actividades/:id/evidencias.</summary>
public sealed record CrearEvidenciaRequestDto(
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("imagenes")] IReadOnlyList<string> Imagenes);

/// <summary>Tarea creada en el Calendario (GET, POST y PATCH /tareas-calendario). No es una actividad.</summary>
public sealed record TareaCalendarioApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("titulo")] string? Titulo,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("responsable")] string? Responsable,
    [property: JsonPropertyName("fecha")] string? Fecha,
    [property: JsonPropertyName("hora")] string? Hora,
    [property: JsonPropertyName("prioridad")] string? Prioridad,
    [property: JsonPropertyName("estado")] string? Estado);

/// <summary>Cuerpo de POST y PATCH /tareas-calendario: se envía la tarea completa tal como está en el formulario.</summary>
public sealed record GuardarTareaCalendarioRequestDto(
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("unidad")] string Unidad,
    [property: JsonPropertyName("responsable")] string Responsable,
    [property: JsonPropertyName("fecha")] string Fecha,
    [property: JsonPropertyName("hora")] string Hora,
    [property: JsonPropertyName("prioridad")] string Prioridad,
    [property: JsonPropertyName("estado")] string Estado);
