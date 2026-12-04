using System.Collections.Concurrent;
using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Sensors;

/// <summary>
/// Sensores IoT contra la API NestJS (iot/monitoreo): sensores, lecturas, alertas, tipos y la conexión con el broker.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/sensores.md. Las lecturas las guarda el backend: llegan por MQTT (puente del backend)
/// o por HTTP (<c>POST /sensor-lecturas</c>). El escritorio solo las consulta.</para>
/// <para>Los formularios trabajan con nombres («Lote 3 (Hortalizas)», «Temperatura»). Al guardar, los nombres se
/// traducen a los ids del backend con Territorio, los tipos y las configuraciones de conexión.</para>
/// <para>«Sensor» (monitoreo) y «SensorRegistrado» (tabla de registro) son el mismo registro de <c>/sensores</c>.</para>
/// </remarks>
public sealed class ApiSensoresService(IApiClient api, ITerritorioService territorio, TimeProvider? reloj = null) : ISensoresService
{
    internal const string SinSublote = "Sin sublote";
    internal const string SinCultivo = "Sin cultivo";
    internal const string SinLote = "Sin lote";
    internal const string SinUnidad = "Sin unidad";

    private static readonly CultureInfo Co = CultureInfo.GetCultureInfo("es-CO");
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <summary>SE1: el backend no guarda la imagen del tipo de sensor; se conserva mientras la app esté abierta.</summary>
    private readonly ConcurrentDictionary<string, string> _imagenesTipo = new(StringComparer.OrdinalIgnoreCase);

    // ── Sensores ──

    public async Task<IReadOnlyList<Sensor>> ObtenerSensoresAsync(CancellationToken cancellationToken = default) =>
        (await SensoresDtoAsync(cancellationToken)).Select(MapearSensor).ToList();

    private async Task<List<SensorApiDto>> SensoresDtoAsync(CancellationToken cancellationToken) =>
        (await api.GetAsync<List<SensorApiDto>>(ApiEndpoints.Sensores, cancellationToken)).Where(s => !string.IsNullOrEmpty(s.Id)).ToList();

    /// <summary>
    /// El registro (nombre, tipo, ubicación, rango…) se guarda en <see cref="GuardarRegistradoAsync"/>. Aquí solo se
    /// guarda «Conectar / Desconectar» (activo) de un sensor existente.
    /// </summary>
    public async Task<Sensor> GuardarSensorAsync(Sensor sensor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        var lista = await SensoresDtoAsync(cancellationToken);
        var actual = lista.FirstOrDefault(s => s.Id == sensor.Id)
            ?? lista.FirstOrDefault(s => !string.IsNullOrEmpty(sensor.Codigo) && s.Codigo == sensor.Codigo);
        if (actual is null)
        {
            return sensor;
        }

        var activo = sensor.Estado != EstadoSensor.Desconectado;
        if (actual.Activo != activo)
        {
            actual = await api.PatchAsync<SensorApiDto>(ApiEndpoints.Sensor(actual.Id!), new ActivarSensorRequestDto(activo), cancellationToken);
        }

        return MapearSensor(actual);
    }

    public Task EliminarSensorAsync(string id, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.Sensor(id), cancellationToken: cancellationToken);

    /// <summary>Promedio de cada bloque de 3 horas de las últimas 24 horas (solo los bloques con lecturas).</summary>
    public async Task<IReadOnlyList<PuntoHistorico>> ObtenerHistoricoAsync(string sensorId, CancellationToken cancellationToken = default) =>
        (await LecturasAsync(sensorId, cancellationToken))
            .GroupBy(l => { var h = l.Fecha; return new DateTime(h.Year, h.Month, h.Day, h.Hour / 3 * 3, 0, 0, DateTimeKind.Unspecified); })
            .OrderBy(g => g.Key)
            .Select(g => new PuntoHistorico(g.Key.ToString("HH:mm", CultureInfo.InvariantCulture), Math.Round(g.Average(l => l.Valor), 2)))
            .ToList();

    /// <summary>Las 50 lecturas más recientes de las últimas 24 horas, de la más nueva a la más antigua.</summary>
    public async Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasRecientesAsync(string sensorId, CancellationToken cancellationToken = default) =>
        (await LecturasAsync(sensorId, cancellationToken)).OrderByDescending(l => l.Fecha).Take(50).ToList();

    public async Task<IReadOnlyList<LecturaSensor>> ObtenerLecturasDelDiaAsync(string sensorId, CancellationToken cancellationToken = default) =>
        (await LecturasAsync(sensorId, cancellationToken)).OrderByDescending(l => l.Fecha).ToList();

    private async Task<List<LecturaSensor>> LecturasAsync(string sensorId, CancellationToken cancellationToken) =>
        (await api.GetAsync<List<LecturaSensorApiDto>>(ApiEndpoints.LecturasSensor(sensorId, 24), cancellationToken))
            .Where(l => l.Fecha is not null && l.Valor is not null)
            .Select(l => new LecturaSensor(l.Fecha!.Value.ToLocalTime().DateTime, l.Valor!.Value))
            .ToList();

    public async Task<IReadOnlyList<AlertaSensor>> ObtenerAlertasAsync(CancellationToken cancellationToken = default) =>
        (await api.GetAsync<List<AlertaSensorApiDto>>(ApiEndpoints.AlertasSensores, cancellationToken))
            .Where(a => a.Fecha is not null)
            .Select(a =>
            {
                var unidad = string.IsNullOrWhiteSpace(a.Unidad) ? string.Empty : " " + a.Unidad.Trim();
                return new AlertaSensor(
                    a.Fecha!.Value.ToLocalTime().DateTime, a.Sensor ?? string.Empty, Texto(a.Lote, "—"), Texto(a.Sublote, "—"),
                    $"{Numero(a.Valor ?? 0)}{unidad}", $"{Numero(a.Umbral ?? 0)}{unidad}", Texto(a.Tipo, "—"), Texto(a.NotificadoA, "—"), a.Activa == true);
            })
            .ToList();

    // ── Registro de sensores ──

    public async Task<IReadOnlyList<SensorRegistrado>> ObtenerRegistradosAsync(CancellationToken cancellationToken = default) =>
        (await SensoresDtoAsync(cancellationToken)).OrderByDescending(s => int.TryParse(s.Id, out var n) ? n : 0).Select(MapearRegistrado).ToList();

    public async Task<SensorRegistrado> GuardarRegistradoAsync(SensorRegistrado sensor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sensor);

        // En la edición desde el detalle el formulario no trae el id: se busca por código, como en el prototipo.
        var lista = await SensoresDtoAsync(cancellationToken);
        var existente = lista.FirstOrDefault(s => !string.IsNullOrEmpty(sensor.Id) && s.Id == sensor.Id)
            ?? lista.FirstOrDefault(s => !string.IsNullOrEmpty(sensor.Codigo) && string.Equals(s.Codigo, sensor.Codigo, StringComparison.OrdinalIgnoreCase));

        var tipo = (await TiposAsync(cancellationToken)).FirstOrDefault(t => string.Equals(t.Nombre, sensor.Tipo.Trim(), StringComparison.CurrentCultureIgnoreCase))
            ?? throw new ServicioDatosException(ErroresDatos.Invalido($"El tipo de sensor «{sensor.Tipo}» no existe. Créalo primero en la pestaña Tipos."));
        var configuracion = string.IsNullOrWhiteSpace(sensor.Configuracion)
            ? null
            : (await ConfiguracionesAsync(cancellationToken)).FirstOrDefault(c => string.Equals(c.Name?.Trim(), sensor.Configuracion.Trim(), StringComparison.CurrentCultureIgnoreCase));
        var ubicacion = await ResolverUbicacionAsync(sensor.UnidadProductiva, sensor.Lote, sensor.Sublote, sensor.Cultivo, cancellationToken);

        var esMqtt = string.Equals(sensor.Protocolo, "MQTT", StringComparison.OrdinalIgnoreCase);
        var cuerpo = new GuardarSensorRequestDto(
            sensor.Nombre.Trim(), string.IsNullOrWhiteSpace(sensor.Codigo) ? null : sensor.Codigo.Trim(), Entero(tipo.Id)!.Value,
            esMqtt ? "MQTT" : "HTTP", esMqtt ? null : sensor.Url.Trim(), esMqtt ? sensor.Topico.Trim() : null,
            sensor.Minimo, sensor.Maximo, sensor.Activo,
            ubicacion.CultivoId, ubicacion.LoteId, ubicacion.SubloteId, Entero(configuracion?.Id));

        var guardado = existente is null
            ? await api.PostAsync<SensorApiDto>(ApiEndpoints.Sensores, cuerpo, cancellationToken)
            : await api.PatchAsync<SensorApiDto>(ApiEndpoints.Sensor(existente.Id!), cuerpo, cancellationToken);
        return MapearRegistrado(guardado);
    }

    // ── Tipos ──

    public async Task<IReadOnlyList<TipoSensor>> ObtenerTiposAsync(CancellationToken cancellationToken = default) =>
        (await TiposAsync(cancellationToken))
            .Select(t => t with { Imagen = _imagenesTipo.TryGetValue(t.Nombre, out var imagen) ? imagen : null })
            .ToList();

    /// <summary>GET /tipos-sensores; el aprendiz no tiene «sensores.tipos», así que ve los tipos de sus sensores.</summary>
    private async Task<List<TipoSensor>> TiposAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await api.GetAsync<List<TipoSensorApiDto>>(ApiEndpoints.TiposSensores, cancellationToken))
                .Where(t => !string.IsNullOrEmpty(t.Id) && !string.IsNullOrWhiteSpace(t.Nombre))
                .Select(t => new TipoSensor(t.Id!, t.Nombre!.Trim(), t.Unidad?.Trim() ?? string.Empty, t.Decimales ?? 0, t.TtlMinutos ?? 10,
                    string.IsNullOrWhiteSpace(t.Descripcion) ? "Sin descripción" : t.Descripcion.Trim()))
                .OrderBy(t => t.Nombre, StringComparer.CurrentCulture)
                .ToList();
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return (await SensoresDtoAsync(cancellationToken))
                .Where(s => s.Tipo is { Id: not null, Nombre: not null })
                .GroupBy(s => s.Tipo!.Id)
                .Select(g => g.First().Tipo!)
                .Select(t => new TipoSensor(t.Id!, t.Nombre!.Trim(), t.Unidad?.Trim() ?? string.Empty, t.Decimales ?? 0, t.TtlMinutos ?? 10, "Sin descripción"))
                .ToList();
        }
    }

    public async Task<TipoSensor> GuardarTipoAsync(TipoSensor tipo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        var existente = (await TiposAsync(cancellationToken)).FirstOrDefault(t => string.Equals(t.Nombre, tipo.Nombre.Trim(), StringComparison.CurrentCultureIgnoreCase));
        var cuerpo = new GuardarTipoSensorRequestDto(
            tipo.Nombre.Trim(), tipo.Medida.Trim(), Math.Max(0, tipo.Decimales), tipo.Descripcion == "Sin descripción" ? null : tipo.Descripcion.Trim(),
            Math.Max(1, tipo.TiempoVidaMinutos));
        var dto = existente is null
            ? await api.PostAsync<TipoSensorApiDto>(ApiEndpoints.TiposSensores, cuerpo, cancellationToken)
            : await api.PatchAsync<TipoSensorApiDto>(ApiEndpoints.TipoSensor(existente.Id), cuerpo, cancellationToken);
        if (!string.IsNullOrEmpty(tipo.Imagen))
        {
            _imagenesTipo[tipo.Nombre.Trim()] = tipo.Imagen;
        }

        return tipo with { Id = dto.Id ?? existente?.Id ?? string.Empty, Nombre = tipo.Nombre.Trim() };
    }

    // ── Conexión con el broker ──

    private Task<List<ConfigIotApiDto>> ConfiguracionesAsync(CancellationToken cancellationToken) =>
        api.GetAsync<List<ConfigIotApiDto>>(ApiEndpoints.ConfiguracionesIot, cancellationToken);

    /// <summary>La configuración que se edita: la primera activa (o la primera, si ninguna está activa).</summary>
    private static ConfigIotApiDto? Principal(List<ConfigIotApiDto> configuraciones) =>
        configuraciones.FirstOrDefault(c => c.Activo == true) ?? configuraciones.FirstOrDefault();

    public async Task<ConexionSensores> ObtenerConexionAsync(CancellationToken cancellationToken = default)
    {
        var c = Principal(await ConfiguracionesAsync(cancellationToken));
        if (c is null)
        {
            return new ConexionSensores(string.Empty, "MQTT", string.Empty, 8883, string.Empty, string.Empty, SinSublote, string.Empty, string.Empty,
                string.Empty, false, true, false);
        }

        var catalogo = await CatalogoAsync(cancellationToken);
        var lote = catalogo.Lotes.FirstOrDefault(l => l.Lote.Id == c.LoteId);
        var sublote = catalogo.Sublotes.FirstOrDefault(s => s.Id == c.SubLoteId);
        return new ConexionSensores(
            c.Name ?? string.Empty, c.Protocol ?? "MQTT", c.Broker ?? string.Empty, c.Port ?? 1883, c.TopicPrefix ?? string.Empty,
            lote.Lote is null ? string.Empty : TextoLote(lote.Lote.Nombre, lote.Unidad), sublote?.Nombre ?? SinSublote,
            c.DefaultTopics ?? string.Empty, c.CustomTopics ?? string.Empty, c.Username ?? string.Empty, c.TienePassword == true, c.Activo != false,
            c.AutoDiscover == true);
    }

    public async Task GuardarConexionAsync(ConexionSensores conexion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        if (string.IsNullOrWhiteSpace(conexion.Nombre) || string.IsNullOrWhiteSpace(conexion.Servidor) || conexion.Puerto is < 1 or > 65535)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("Escribe el nombre, el servidor y un puerto válido (1 a 65535)."));
        }

        var actual = Principal(await ConfiguracionesAsync(cancellationToken));
        var ubicacion = await ResolverUbicacionAsync(null, conexion.Lote, conexion.Sublote, null, cancellationToken);
        var cuerpo = new GuardarConfigIotRequestDto(
            conexion.Nombre.Trim(), conexion.Servidor.Trim(), conexion.Puerto, string.Equals(conexion.Protocolo, "HTTP", StringComparison.OrdinalIgnoreCase) ? "HTTP" : "MQTT",
            conexion.Prefijo.Trim(), conexion.TopicosDefecto, conexion.TopicosPersonalizados, ubicacion.LoteId, ubicacion.SubloteId,
            conexion.Usuario.Trim(), string.IsNullOrEmpty(conexion.NuevaContrasena) ? null : conexion.NuevaContrasena, conexion.Activa, conexion.Descubrimiento);
        if (actual is null)
        {
            await api.PostAsync<ConfigIotApiDto>(ApiEndpoints.ConfiguracionesIot, cuerpo, cancellationToken);
        }
        else
        {
            await api.PatchAsync<ConfigIotApiDto>(ApiEndpoints.ConfiguracionIot(actual.Id!), cuerpo, cancellationToken);
        }
    }

    public async Task<PruebaConexion> ProbarConexionAsync(string servidor, int puerto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(servidor) || puerto is < 1 or > 65535)
        {
            return new PruebaConexion(false, "Escribe el servidor y un puerto válido (1 a 65535).");
        }

        var r = await api.PostAsync<ProbarConexionApiDto>(ApiEndpoints.ProbarConexionIot, new ProbarConexionRequestDto(servidor.Trim(), puerto), cancellationToken);
        return new PruebaConexion(r.Ok == true, r.Mensaje ?? (r.Ok == true ? "Conexión correcta" : "No se pudo conectar"));
    }

    public async Task<EstadoBroker> ObtenerEstadoBrokerAsync(CancellationToken cancellationToken = default)
    {
        var c = Principal(await ConfiguracionesAsync(cancellationToken));
        if (c?.Id is null)
        {
            return new EstadoBroker(false, "—", 0, 0, 0, null);
        }

        var e = await api.GetAsync<EstadoPuenteApiDto>(ApiEndpoints.EstadoConfiguracionIot(c.Id), cancellationToken);
        return new EstadoBroker(e.Conectado == true, Red(c.Broker, c.Port), e.SensoresEscuchando ?? 0, e.SensoresTotal ?? 0,
            e.MensajesUltimoMinuto ?? 0, e.UltimoMensaje);
    }

    /// <summary>«Local (sin internet)» si el broker está en la red local; si no, «Internet», con «(TLS)» en el puerto seguro.</summary>
    internal static string Red(string? broker, int? puerto)
    {
        var texto = (broker ?? string.Empty).Trim();
        var tls = puerto is 8883 or 8884 || texto.StartsWith("mqtts://", StringComparison.OrdinalIgnoreCase) || texto.StartsWith("wss://", StringComparison.OrdinalIgnoreCase);
        var host = texto.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(texto, UriKind.Absolute, out var uri) ? uri.Host : texto.Split(':')[0];
        if (host.Length == 0)
        {
            return "—";
        }

        var local = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || (System.Net.IPAddress.TryParse(host, out var ip) && EsPrivada(ip));
        return local ? "Local (sin internet)" : tls ? "Internet (TLS)" : "Internet";
    }

    private static bool EsPrivada(System.Net.IPAddress ip)
    {
        if (System.Net.IPAddress.IsLoopback(ip))
        {
            return true;
        }

        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254));
    }

    /// <summary>
    /// Hasta 3 consultas de 10 s (el cliente HTTP corta a los 15 s): el servidor devuelve el mensaje de los últimos 30 s o espera el siguiente.
    /// </summary>
    public async Task<MensajeEscuchado> EscucharTopicoAsync(string topico, CancellationToken cancellationToken = default)
    {
        var t = (topico ?? string.Empty).Trim();
        if (t.Length == 0 || t.Contains('#', StringComparison.Ordinal) || t.Contains('+', StringComparison.Ordinal))
        {
            return new MensajeEscuchado(false, t, string.Empty, null, "Escribe un tópico MQTT sin comodines (# o +).");
        }

        MensajeEscuchadoApiDto? r = null;
        for (var intento = 0; intento < 3; intento++)
        {
            r = await api.GetAsync<MensajeEscuchadoApiDto>(ApiEndpoints.EscucharIot(t, 10), cancellationToken);
            if (r.Recibido == true)
            {
                return new MensajeEscuchado(true, Texto(r.Topico, t), r.Mensaje ?? string.Empty, r.Fecha, string.Empty);
            }

            if (r.Motivo?.Contains("no está conectado", StringComparison.OrdinalIgnoreCase) == true)
            {
                break;
            }
        }

        return new MensajeEscuchado(false, t, string.Empty, null, Texto(r?.Motivo, "No llegó ningún mensaje a ese tópico."));
    }

    // ── Opciones de los formularios ──

    public async Task<OpcionesSensores> ObtenerOpcionesAsync(CancellationToken cancellationToken = default)
    {
        var tipos = await TiposAsync(cancellationToken);
        var configuraciones = await ConfiguracionesAsync(cancellationToken);
        var catalogo = await CatalogoAsync(cancellationToken);
        return new OpcionesSensores(
            tipos.Select(t => string.IsNullOrEmpty(t.Medida) ? t.Nombre : $"{t.Nombre} ({t.Medida})").ToList(),
            configuraciones.Select(c => c.Name?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Select(n => n!).Distinct().ToList(),
            catalogo.Unidades.Select(u => u.Nombre).Distinct().ToList(),
            catalogo.Lotes.Select(l => TextoLote(l.Lote.Nombre, l.Unidad)).Distinct().ToList(),
            [SinSublote, .. catalogo.Sublotes.Select(s => s.Nombre).Distinct()],
            [.. catalogo.Cultivos.Where(c => c.Estado is not (EstadoCultivo.Finalizado or EstadoCultivo.Cancelado)).Select(c => c.Nombre).Distinct(), SinCultivo]);
    }

    // ── Territorio: nombres ↔ ids ──

    private sealed record Catalogo(
        IReadOnlyList<UnidadProductiva> Unidades,
        IReadOnlyList<(Lote Lote, string Unidad)> Lotes,
        IReadOnlyList<Sublote> Sublotes,
        IReadOnlyList<Cultivo> Cultivos);

    private async Task<Catalogo> CatalogoAsync(CancellationToken cancellationToken)
    {
        var unidades = (await territorio.ObtenerUnidadesAsync(cancellationToken)).Where(u => u.Estado != EstadoUnidad.Inactiva).ToList();
        var lotes = new List<(Lote, string)>();
        var sublotes = new List<Sublote>();
        var cultivos = new List<Cultivo>();
        foreach (var unidad in unidades)
        {
            lotes.AddRange((await territorio.ObtenerLotesAsync(unidad.Id, cancellationToken)).Where(l => l.Estado == EstadoArea.Activo).Select(l => (l, unidad.Nombre)));
            sublotes.AddRange((await territorio.ObtenerSublotesAsync(unidad.Id, cancellationToken)).Where(s => s.Estado == EstadoArea.Activo));
            cultivos.AddRange(await territorio.ObtenerCultivosAsync(unidad.Id, cancellationToken));
        }

        return new Catalogo(unidades, lotes, sublotes, cultivos);
    }

    internal sealed record UbicacionIds(int? LoteId, int? SubloteId, int? CultivoId);

    /// <summary>
    /// «Lote 3 (Hortalizas)» o «Lote 3» con la unidad aparte → id del lote; el sublote y el cultivo se buscan dentro de
    /// ese lote. «Sin sublote» y «Sin cultivo» quedan vacíos.
    /// </summary>
    private async Task<UbicacionIds> ResolverUbicacionAsync(string? unidad, string? lote, string? sublote, string? cultivo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(lote) || lote.Trim() == SinLote)
        {
            return new UbicacionIds(null, null, null);
        }

        var (nombreLote, nombreUnidad) = PartirLote(lote);
        nombreUnidad ??= string.IsNullOrWhiteSpace(unidad) ? null : unidad.Trim();
        var catalogo = await CatalogoAsync(cancellationToken);
        var candidatos = catalogo.Lotes.Where(l => Igual(l.Lote.Nombre, nombreLote)).ToList();
        var (encontrado, _) = candidatos.FirstOrDefault(l => nombreUnidad is null || Igual(l.Unidad, nombreUnidad));
        if (encontrado is null)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido($"El lote «{lote.Trim()}» no existe en Territorio."));
        }

        var sub = string.IsNullOrWhiteSpace(sublote) || sublote.Trim() == SinSublote
            ? null
            : catalogo.Sublotes.FirstOrDefault(s => s.LoteId == encontrado.Id && Igual(s.Nombre, sublote))
                ?? throw new ServicioDatosException(ErroresDatos.Invalido($"El sublote «{sublote.Trim()}» no está en {encontrado.Nombre}."));
        var cul = string.IsNullOrWhiteSpace(cultivo) || cultivo.Trim() == SinCultivo
            ? null
            : catalogo.Cultivos.FirstOrDefault(c => c.LoteId == encontrado.Id && Igual(c.Nombre, cultivo))
                ?? throw new ServicioDatosException(ErroresDatos.Invalido($"El cultivo «{cultivo.Trim()}» no está sembrado en {encontrado.Nombre}."));
        return new UbicacionIds(Entero(encontrado.Id), Entero(sub?.Id), Entero(cul?.Id));
    }

    internal static (string Lote, string? Unidad) PartirLote(string texto)
    {
        var t = texto.Trim();
        var abre = t.LastIndexOf(" (", StringComparison.Ordinal);
        return abre > 0 && t.EndsWith(')') ? (t[..abre].Trim(), t[(abre + 2)..^1].Trim()) : (t, null);
    }

    private static string TextoLote(string lote, string unidad) => $"{lote} ({unidad})";

    private static bool Igual(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.CurrentCultureIgnoreCase);

    // ── Mapeos ──

    internal Sensor MapearSensor(SensorApiDto s)
    {
        var unidad = Texto(s.UnidadProductiva, SinUnidad);
        var lote = Texto(s.Lote, SinLote);
        var sublote = Texto(s.Sublote, SinSublote);
        var cultivo = Texto(s.Cultivo, SinCultivo);
        var min = s.Min ?? 0;
        var max = s.Max ?? 0;
        var conectado = s.Conectado == true && s.UltimoValor is not null;
        var estado = !conectado ? EstadoSensor.Desconectado
            : s.Condicion is "Exceso" or "Déficit" ? EstadoSensor.FueraDeRango
            : EstadoSensor.EnRango;
        return new Sensor(
            s.Id!, Texto(s.Nombre, "Sensor"), s.Codigo ?? string.Empty, Ubicacion(unidad, lote, sublote, cultivo), unidad, lote, Texto(s.Tipo?.Nombre, "—"),
            s.UltimoValor ?? 0, s.Tipo?.Unidad?.Trim() ?? string.Empty, min, max, estado, Actualizado(s, conectado), s.LecturasRecientes ?? [],
            s.Protocolo ?? "MQTT", s.MqttTopic ?? string.Empty, s.EndpointUrl ?? string.Empty, s.Configuracion ?? string.Empty, s.Activo != false,
            sublote, cultivo, s.UnidadProductivaId, s.LoteId, s.SubLoteId, s.CultivoId, s.UltimaMedicion);
    }

    internal static SensorRegistrado MapearRegistrado(SensorApiDto s)
    {
        var unidad = Texto(s.UnidadProductiva, SinUnidad);
        var lote = Texto(s.Lote, SinLote);
        var sublote = Texto(s.Sublote, SinSublote);
        var cultivo = Texto(s.Cultivo, SinCultivo);
        return new SensorRegistrado(
            s.Id ?? string.Empty, Texto(s.Nombre, "Sensor"), s.Codigo ?? string.Empty, Texto(s.Tipo?.Nombre, "—"), unidad, lote, sublote, cultivo,
            $"{lote} · {(sublote == SinSublote ? cultivo : sublote.Replace("Sublote ", string.Empty, StringComparison.Ordinal))}",
            s.Protocolo ?? "MQTT", s.MqttTopic ?? string.Empty, s.EndpointUrl ?? string.Empty, s.Configuracion ?? string.Empty,
            s.Min ?? 0, s.Max ?? 0, s.Tipo?.Unidad?.Trim() ?? string.Empty, s.Activo != false);
    }

    private static string Ubicacion(string unidad, string lote, string sublote, string cultivo) =>
        $"{unidad} · {lote} · {(sublote == SinSublote ? cultivo : sublote)}";

    /// <summary>«Hace 8 s», «Hace 3 min» o, sin lecturas recientes, «Visto hace 47 min (TTL 15 min)».</summary>
    private string Actualizado(SensorApiDto s, bool conectado)
    {
        var ahora = _reloj.GetUtcNow();
        if (s.Activo == false)
        {
            return "Desconectado";
        }

        if (conectado && s.UltimaMedicion is { } medicion)
        {
            return "Hace " + Lapso(ahora - medicion);
        }

        var visto = s.UltimaMedicion ?? s.Visto;
        return visto is null ? "Sin lecturas" : $"Visto hace {Lapso(ahora - visto.Value)} (TTL {s.Tipo?.TtlMinutos ?? 10} min)";
    }

    private static string Lapso(TimeSpan t) =>
        t.TotalSeconds < 60 ? $"{Math.Max(0, (int)t.TotalSeconds)} s"
        : t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes} min"
        : t.TotalHours < 48 ? $"{(int)t.TotalHours} h"
        : $"{(int)t.TotalDays} días";

    private static string Texto(string? valor, string siVacio) => string.IsNullOrWhiteSpace(valor) ? siVacio : valor.Trim();

    private static string Numero(double valor) => valor.ToString("#,0.##", Co);

    private static int? Entero(string? id) => int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
}
