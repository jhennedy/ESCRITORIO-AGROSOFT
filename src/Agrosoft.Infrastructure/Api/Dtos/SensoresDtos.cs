using System.Text.Json.Serialization;

namespace Agrosoft.Infrastructure.Api.Dtos;

// DTOs de Sensores (iot/monitoreo: MonitoreoIotService.vistaSensor, historial, listarAlertas, vistaConfig; CrearSensorDto,
// GuardarConfigDto) y de tipos-sensores (CrearTipoSensoresDto). Ver docs/api/sensores.md.

/// <summary>Tipo del sensor dentro de GET /sensores.</summary>
public sealed record TipoEnSensorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("decimales")] int? Decimales,
    [property: JsonPropertyName("ttlMinutos")] int? TtlMinutos);

/// <summary>Sensor de GET /sensores (vistaSensor).</summary>
public sealed record SensorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("codigo")] string? Codigo,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("tipo")] TipoEnSensorApiDto? Tipo,
    [property: JsonPropertyName("protocolo")] string? Protocolo,
    [property: JsonPropertyName("endpointUrl")] string? EndpointUrl,
    [property: JsonPropertyName("mqttTopic")] string? MqttTopic,
    [property: JsonPropertyName("min")] double? Min,
    [property: JsonPropertyName("max")] double? Max,
    [property: JsonPropertyName("activo")] bool? Activo,
    [property: JsonPropertyName("cultivoId"), JsonConverter(typeof(StringOrNumberConverter))] string? CultivoId,
    [property: JsonPropertyName("cultivo")] string? Cultivo,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("lote")] string? Lote,
    [property: JsonPropertyName("unidadProductivaId"), JsonConverter(typeof(StringOrNumberConverter))] string? UnidadProductivaId,
    [property: JsonPropertyName("unidadProductiva")] string? UnidadProductiva,
    [property: JsonPropertyName("subLoteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubLoteId,
    [property: JsonPropertyName("sublote")] string? Sublote,
    [property: JsonPropertyName("globalConfigId"), JsonConverter(typeof(StringOrNumberConverter))] string? GlobalConfigId,
    [property: JsonPropertyName("configuracion")] string? Configuracion,
    [property: JsonPropertyName("ultimoValor")] double? UltimoValor,
    [property: JsonPropertyName("ultimaMedicion")] DateTimeOffset? UltimaMedicion,
    [property: JsonPropertyName("visto")] DateTimeOffset? Visto,
    [property: JsonPropertyName("conectado")] bool? Conectado,
    [property: JsonPropertyName("condicion")] string? Condicion,
    [property: JsonPropertyName("lecturasRecientes")] List<double>? LecturasRecientes);

/// <summary>Cuerpo de POST/PATCH /sensores (CrearSensorDto). Los nulos no se envían.</summary>
public sealed record GuardarSensorRequestDto(
    [property: JsonPropertyName("nombre_sensor")] string NombreSensor,
    [property: JsonPropertyName("codigo")] string? Codigo,
    [property: JsonPropertyName("tipo_sensor_id")] int TipoSensorId,
    [property: JsonPropertyName("protocolo")] string Protocolo,
    [property: JsonPropertyName("endpoint_url")] string? EndpointUrl,
    [property: JsonPropertyName("mqtt_topic")] string? MqttTopic,
    [property: JsonPropertyName("valor_minimo_sensor")] double ValorMinimo,
    [property: JsonPropertyName("valor_maximo_sensor")] double ValorMaximo,
    [property: JsonPropertyName("activo")] bool Activo,
    [property: JsonPropertyName("cultivoId")] int? CultivoId,
    [property: JsonPropertyName("lote_id")] int? LoteId,
    [property: JsonPropertyName("sub_lote_id")] int? SubLoteId,
    [property: JsonPropertyName("global_config_id")] int? GlobalConfigId);

/// <summary>PATCH /sensores/:id solo con «activo» (conectar o desconectar).</summary>
public sealed record ActivarSensorRequestDto([property: JsonPropertyName("activo")] bool Activo);

/// <summary>Lectura de GET /sensores/:id/lecturas?horas=N (historial).</summary>
public sealed record LecturaSensorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("valor")] double? Valor,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("condicion")] string? Condicion);

/// <summary>Alerta de GET /sensor-alertas.</summary>
public sealed record AlertaSensorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("sensor")] string? Sensor,
    [property: JsonPropertyName("lote")] string? Lote,
    [property: JsonPropertyName("sublote")] string? Sublote,
    [property: JsonPropertyName("valor")] double? Valor,
    [property: JsonPropertyName("umbral")] double? Umbral,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("tipo")] string? Tipo,
    [property: JsonPropertyName("notificadoA")] string? NotificadoA,
    [property: JsonPropertyName("activa")] bool? Activa);

/// <summary>Tipo de GET /tipos-sensores (fila de la tabla).</summary>
public sealed record TipoSensorApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("nombre")] string? Nombre,
    [property: JsonPropertyName("unidad")] string? Unidad,
    [property: JsonPropertyName("decimales")] int? Decimales,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("ttl_minutos")] int? TtlMinutos);

/// <summary>Cuerpo de POST/PATCH /tipos-sensores (CrearTipoSensoresDto).</summary>
public sealed record GuardarTipoSensorRequestDto(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("unidad")] string Unidad,
    [property: JsonPropertyName("decimales")] int Decimales,
    [property: JsonPropertyName("descripcion")] string? Descripcion,
    [property: JsonPropertyName("ttl_minutos")] int TtlMinutos);

/// <summary>Configuración de GET /iot-global-config (vistaConfig; la contraseña nunca llega).</summary>
public sealed record ConfigIotApiDto(
    [property: JsonPropertyName("id"), JsonConverter(typeof(StringOrNumberConverter))] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("broker")] string? Broker,
    [property: JsonPropertyName("port")] int? Port,
    [property: JsonPropertyName("protocol")] string? Protocol,
    [property: JsonPropertyName("topicPrefix")] string? TopicPrefix,
    [property: JsonPropertyName("defaultTopics")] string? DefaultTopics,
    [property: JsonPropertyName("customTopics")] string? CustomTopics,
    [property: JsonPropertyName("loteId"), JsonConverter(typeof(StringOrNumberConverter))] string? LoteId,
    [property: JsonPropertyName("subLoteId"), JsonConverter(typeof(StringOrNumberConverter))] string? SubLoteId,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("tienePassword")] bool? TienePassword,
    [property: JsonPropertyName("activo")] bool? Activo,
    [property: JsonPropertyName("autoDiscover")] bool? AutoDiscover);

/// <summary>Cuerpo de POST/PATCH /iot-global-config (GuardarConfigDto). La contraseña solo se envía si se escribió una nueva.</summary>
public sealed record GuardarConfigIotRequestDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("broker")] string Broker,
    [property: JsonPropertyName("port")] int Port,
    [property: JsonPropertyName("protocol")] string Protocol,
    [property: JsonPropertyName("topic_prefix")] string TopicPrefix,
    [property: JsonPropertyName("default_topics")] string DefaultTopics,
    [property: JsonPropertyName("custom_topics")] string CustomTopics,
    [property: JsonPropertyName("lote_id")] int? LoteId,
    [property: JsonPropertyName("sub_lote_id")] int? SubLoteId,
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("password")] string? Password,
    [property: JsonPropertyName("activo")] bool Activo,
    [property: JsonPropertyName("auto_discover")] bool AutoDiscover);

/// <summary>Cuerpo de POST /iot-global-config/probar.</summary>
public sealed record ProbarConexionRequestDto(
    [property: JsonPropertyName("broker")] string Broker,
    [property: JsonPropertyName("port")] int Port);

/// <summary>Respuesta de POST /iot-global-config/probar.</summary>
public sealed record ProbarConexionApiDto(
    [property: JsonPropertyName("ok")] bool? Ok,
    [property: JsonPropertyName("mensaje")] string? Mensaje);

/// <summary>Respuesta de GET /iot-global-config/:id/estado (estado del puente MQTT con el broker).</summary>
public sealed record EstadoPuenteApiDto(
    [property: JsonPropertyName("conectado")] bool? Conectado,
    [property: JsonPropertyName("mensajes_ultimo_minuto")] int? MensajesUltimoMinuto,
    [property: JsonPropertyName("ultimo_mensaje")] DateTimeOffset? UltimoMensaje,
    [property: JsonPropertyName("sensores_escuchando")] int? SensoresEscuchando,
    [property: JsonPropertyName("sensores_total")] int? SensoresTotal,
    [property: JsonPropertyName("error")] string? Error);

/// <summary>Respuesta de GET /iot-global-config/escuchar.</summary>
public sealed record MensajeEscuchadoApiDto(
    [property: JsonPropertyName("recibido")] bool? Recibido,
    [property: JsonPropertyName("topico")] string? Topico,
    [property: JsonPropertyName("mensaje")] string? Mensaje,
    [property: JsonPropertyName("fecha")] DateTimeOffset? Fecha,
    [property: JsonPropertyName("motivo")] string? Motivo);
