using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs del inventario del backend NestJS. Contrato verificado contra:
// - inventario/insumos: CrearInsumoDto / InsumoOrmEntity (camelCase; numeric de PostgreSQL llega como texto).
//   tipoInsumo ∈ FERTILIZANTE | PESTICIDA | HERBICIDA | SEMILLA | HERRAMIENTA | MAQUINARIA | OTRO;
//   estado ∈ ACTIVO | INACTIVO | AGOTADO | DADO_DE_BAJA | MANTENIMIENTO. stockUso, precioUnitarioUso y valorInventario
//   los calcula el backend (calcularDerivados).
// - catalogos/categorias (tipo ∈ Insumo | Herramienta), catalogos/proveedores (solo nombre), inventario/almacenes.
// - inventario/movimientos_isumos: CrearMovimientoIsumoDto (tipo ∈ ENTRADA | SALIDA | AJUSTE | TRASLADO).
// - actividades_detalles: reservas de insumos y herramientas de cada actividad (las crea POST /actividades).
// Ver docs/api/inventario.md.

/// <summary>Insumo, herramienta o maquinaria tal como lo devuelven GET, POST y PUT /insumos.</summary>
public sealed record InsumoApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("presentacionTipo")] string? PresentacionTipo,
    [property: JsonPropertyName("presentacionCantidad")] double? PresentacionCantidad,
    [property: JsonPropertyName("presentacionUnidad")] string? PresentacionUnidad,
    [property: JsonPropertyName("unidadUso")] string? UnidadUso,
    [property: JsonPropertyName("tipoMateria")] string? TipoMateria,
    [property: JsonPropertyName("factorConversionUso")] double? FactorConversionUso,
    [property: JsonPropertyName("stockPresentacion")] double? StockPresentacion,
    [property: JsonPropertyName("stockUso")] double? StockUso,
    [property: JsonPropertyName("stockReservado")] double? StockReservado,
    [property: JsonPropertyName("stockMinimo")] double? StockMinimo,
    [property: JsonPropertyName("precioUnitarioPresentacion")] decimal? PrecioUnitarioPresentacion,
    [property: JsonPropertyName("precioUnitarioUso")] decimal? PrecioUnitarioUso,
    [property: JsonPropertyName("costoAdquisicion")] decimal? CostoAdquisicion,
    [property: JsonPropertyName("valorResidual")] decimal? ValorResidual,
    [property: JsonPropertyName("vidaUtilHoras")] double? VidaUtilHoras,
    [property: JsonPropertyName("horasUsadas")] double? HorasUsadas,
    [property: JsonPropertyName("categoriaId"), JsonConverter(typeof(StringOrNumberConverter))] string? CategoriaId,
    [property: JsonPropertyName("almacenId"), JsonConverter(typeof(StringOrNumberConverter))] string? AlmacenId,
    [property: JsonPropertyName("proveedorId"), JsonConverter(typeof(StringOrNumberConverter))] string? ProveedorId,
    [property: JsonPropertyName("tipoInsumo")] string? TipoInsumo,
    [property: JsonPropertyName("estado")] string? Estado,
    [property: JsonPropertyName("fechaAdquisicion")] string? FechaAdquisicion,
    [property: JsonPropertyName("fechaUltimoMantenimiento")] string? FechaUltimoMantenimiento,
    [property: JsonPropertyName("fechaBaja")] string? FechaBaja);

/// <summary>
/// Cuerpo de POST y PUT /insumos. Los nulos no se envían. stockReservado nunca se envía: lo administra el backend
/// al crear y completar actividades.
/// </summary>
public sealed record GuardarInsumoRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("presentacionTipo")] string PresentacionTipo,
    [property: JsonPropertyName("presentacionCantidad")] double PresentacionCantidad,
    [property: JsonPropertyName("presentacionUnidad")] string PresentacionUnidad,
    [property: JsonPropertyName("unidadUso")] string UnidadUso,
    [property: JsonPropertyName("tipoMateria")] string TipoMateria,
    [property: JsonPropertyName("factorConversionUso")] double FactorConversionUso,
    [property: JsonPropertyName("stockPresentacion")] double StockPresentacion,
    [property: JsonPropertyName("stockMinimo")] double StockMinimo,
    [property: JsonPropertyName("precioUnitarioPresentacion")] decimal PrecioUnitarioPresentacion,
    [property: JsonPropertyName("costoAdquisicion")] decimal? CostoAdquisicion,
    [property: JsonPropertyName("valorResidual")] decimal? ValorResidual,
    [property: JsonPropertyName("vidaUtilHoras")] int? VidaUtilHoras,
    [property: JsonPropertyName("horasUsadas")] int? HorasUsadas,
    [property: JsonPropertyName("categoriaId")] int CategoriaId,
    [property: JsonPropertyName("almacenId")] int AlmacenId,
    [property: JsonPropertyName("proveedorId")] int ProveedorId,
    [property: JsonPropertyName("tipoInsumo")] string TipoInsumo,
    [property: JsonPropertyName("estado")] string Estado,
    [property: JsonPropertyName("fechaAdquisicion")] string? FechaAdquisicion,
    [property: JsonPropertyName("fechaUltimoMantenimiento")] string? FechaUltimoMantenimiento,
    [property: JsonPropertyName("fechaBaja")] string? FechaBaja);

/// <summary>Categoría (GET /categorias). tipo ∈ Insumo | Herramienta.</summary>
public sealed record CategoriaApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("tipo")] string? Tipo);

/// <summary>Cuerpo de POST y PATCH /categorias.</summary>
public sealed record GuardarCategoriaRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("tipo")] string Tipo);

/// <summary>Proveedor (GET /proveedores): solo nombre.</summary>
public sealed record ProveedorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre);

/// <summary>Cuerpo de POST y PATCH /proveedores.</summary>
public sealed record GuardarProveedorRequestDto([property: JsonPropertyName("nombre")] string Nombre);

/// <summary>Almacén (GET /almacenes).</summary>
public sealed record AlmacenApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("ubicacion")] string? Ubicacion);

/// <summary>Cuerpo de POST y PUT /almacenes (ubicación obligatoria).</summary>
public sealed record GuardarAlmacenRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("ubicacion")] string Ubicacion);

/// <summary>Movimiento (GET /movimientos-insumos/insumo/:id).</summary>
public sealed record MovimientoInsumoApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("cantidadPresentacion")] double? CantidadPresentacion,
    [property: JsonPropertyName("cantidadUso")] double? CantidadUso,
    [property: JsonPropertyName("costoTotal")] decimal? CostoTotal,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("almacenOrigenId"), JsonConverter(typeof(StringOrNumberConverter))] string? AlmacenOrigenId,
    [property: JsonPropertyName("almacenDestinoId"), JsonConverter(typeof(StringOrNumberConverter))] string? AlmacenDestinoId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset? CreatedAt);

/// <summary>Cuerpo de POST /movimientos-insumos. El usuario lo toma el backend del JWT.</summary>
public sealed record CrearMovimientoRequestDto(
    [property: JsonPropertyName("insumoId")] int InsumoId,
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("cantidadPresentacion")] double CantidadPresentacion,
    [property: JsonPropertyName("costoUnitarioPresentacion")] decimal? CostoUnitarioPresentacion,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("actividadId")] int? ActividadId,
    [property: JsonPropertyName("almacenOrigenId")] int? AlmacenOrigenId,
    [property: JsonPropertyName("almacenDestinoId")] int? AlmacenDestinoId);

/// <summary>Actividad (GET /actividades), solo los campos que usa Inventario.</summary>
public sealed record ActividadResumenDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("fecha")] string? Fecha,
    [property: JsonPropertyName("estado")] string? Estado);

/// <summary>Reserva de insumo de una actividad (GET /actividades/:id/insumos-reserva).</summary>
public sealed record ReservaActividadDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("actividadId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActividadId,
    [property: JsonPropertyName("insumoId"), JsonConverter(typeof(StringOrNumberConverter))] string? InsumoId,
    [property: JsonPropertyName("cantidadReservada")] double? CantidadReservada);

/// <summary>Herramienta asignada a una actividad (GET /actividades/:id/herramientas).</summary>
public sealed record HerramientaActividadDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("actividadId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActividadId,
    [property: JsonPropertyName("activoFijoId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActivoFijoId,
    [property: JsonPropertyName("horasEstimadas")] double? HorasEstimadas);

/// <summary>Responsable de una actividad (GET /actividades/:id/responsables, con el nombre del usuario).</summary>
public sealed record ResponsableActividadDto(
    [property: JsonPropertyName("actividadId"), JsonConverter(typeof(StringOrNumberConverter))] string? ActividadId,
    [property: JsonPropertyName("nombre")] string? Nombre);
