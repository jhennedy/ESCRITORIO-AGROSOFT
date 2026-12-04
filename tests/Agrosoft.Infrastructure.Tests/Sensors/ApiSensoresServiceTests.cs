using System.Net;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Territory;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Sensors;
using Agrosoft.Infrastructure.Tests.Api;
using Agrosoft.Infrastructure.Tests.Reports;

namespace Agrosoft.Infrastructure.Tests.Sensors;

/// <summary>Sensores IoT contra /sensores, /sensor-alertas, /tipos-sensores e /iot-global-config.</summary>
public class ApiSensoresServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);

    private const string Sensores = """
        [{"id":3,"codigo":"TMP-003","nombre":"Temperatura estación","tipo":{"id":1,"nombre":"Temperatura","unidad":"°C","decimales":1,"ttlMinutos":10},
          "protocolo":"MQTT","endpointUrl":null,"mqttTopic":"agrosoft/estacion1/temperatura","min":18,"max":30,"activo":true,
          "cultivoId":2,"cultivo":"Tomate","loteId":7,"lote":"Lote Norte","unidadProductivaId":1,"unidadProductiva":"Hortalizas","subLoteId":null,"sublote":null,
          "globalConfigId":1,"configuracion":"EMQX","ultimoValor":31.5,"ultimaMedicion":"2026-12-04T14:59:52Z","visto":"2026-12-04T14:59:52Z",
          "conectado":true,"condicion":"Exceso","estado":"alert","lecturasRecientes":[29,30,31.5]},
         {"id":4,"codigo":"HDS-004","nombre":"Suelo","tipo":{"id":2,"nombre":"Humedad del suelo","unidad":"%","decimales":0,"ttlMinutos":15},
          "protocolo":"MQTT","mqttTopic":"agrosoft/estacion1/suelo","min":35,"max":55,"activo":true,"loteId":7,"lote":"Lote Norte",
          "unidadProductiva":"Hortalizas","ultimoValor":40,"ultimaMedicion":"2026-12-04T14:13:00Z","conectado":false,"condicion":"Sin datos","lecturasRecientes":[40]}]
        """;

    private const string Tipos = """[{"id":1,"nombre":"Temperatura","unidad":"°C","decimales":1,"descripcion":null,"ttl_minutos":10},{"id":2,"nombre":"Humedad del suelo","unidad":"%","decimales":0,"descripcion":"Suelo","ttl_minutos":15}]""";

    private const string Configs = """[{"id":1,"name":"EMQX","broker":"k85cff4f.aka.eu-central-1.emqxsl.com","port":8883,"protocol":"MQTT","topicPrefix":"agrosoft/estacion1/","defaultTopics":"temperatura","customTopics":"","loteId":7,"subLoteId":null,"username":"estacion","tienePassword":true,"activo":true,"autoDiscover":false}]""";

    private static ITerritorioService Territorio() => ApiReportesServiceTests.Falso<ITerritorioService>.Crear(new()
    {
        ["ObtenerUnidadesAsync"] = _ => Task.FromResult<IReadOnlyList<UnidadProductiva>>(
            [new UnidadProductiva("1", "Hortalizas", "", null, "", EstadoUnidad.Activa, default, 1, 1, 1, 0.5)]),
        ["ObtenerLotesAsync"] = _ => Task.FromResult<IReadOnlyList<Lote>>([new Lote("7", "1", "Lote Norte", EstadoArea.Activo, "", [], 2000, new(2, -75))]),
        ["ObtenerSublotesAsync"] = _ => Task.FromResult<IReadOnlyList<Sublote>>([new Sublote("9", "7", "Sublote 1A", EstadoArea.Activo, "", [], 500, new(2, -75))]),
        ["ObtenerCultivosAsync"] = _ => Task.FromResult<IReadOnlyList<Cultivo>>(
            [new Cultivo("2", "1", "7", null, "Tomate", "Hortaliza", default, null, EstadoCultivo.Activo, null, "", 0)]),
    });

    private static ApiFalsa ApiBase() => new ApiFalsa()
        .Responder("GET sensores", HttpStatusCode.OK, Sensores)
        .Responder("GET tipos-sensores", HttpStatusCode.OK, Tipos)
        .Responder("GET iot-global-config", HttpStatusCode.OK, Configs);

    private static ApiSensoresService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()), Territorio(), new RelojFijo(Ahora));

    private static JsonElement Cuerpo(ApiFalsa api, string metodo, string ruta) =>
        JsonDocument.Parse(api.Solicitudes.Last(s => s.Metodo.Method == metodo && s.Ruta == ruta).Cuerpo!).RootElement;

    [Fact]
    public async Task Los_sensores_muestran_su_ultimo_valor_estado_y_ubicacion()
    {
        var lista = await Servicio(ApiBase()).ObtenerSensoresAsync();

        var temp = lista[0];
        Assert.Equal(("3", "Temperatura", 31.5, "°C", EstadoSensor.FueraDeRango, "Hace 8 s", "Hortalizas · Lote Norte · Tomate"),
            (temp.Id, temp.Tipo, temp.Valor, temp.Medida, temp.Estado, temp.Actualizado, temp.Ubicacion));
        Assert.Equal(("agrosoft/estacion1/temperatura", "2", "7"), (temp.Topico, temp.CultivoId, temp.LoteId));

        var suelo = lista[1];
        Assert.Equal((EstadoSensor.Desconectado, "Visto hace 47 min (TTL 15 min)", "Sin cultivo"), (suelo.Estado, suelo.Actualizado, suelo.Cultivo));
    }

    [Fact]
    public async Task Registrar_un_sensor_traduce_los_nombres_a_ids()
    {
        var api = ApiBase().Responder("POST sensores", HttpStatusCode.Created, """{"id":5,"codigo":"LUZ-1","nombre":"Luz","tipo":{"id":1,"nombre":"Temperatura","unidad":"°C"},"lote":"Lote Norte"}""");
        var nuevo = new SensorRegistrado(string.Empty, "Luz", "LUZ-1", "Temperatura", "Hortalizas", "Lote Norte", "Sublote 1A", "Sin cultivo", "",
            "MQTT", " agrosoft/estacion1/luz ", "", "EMQX", 10, 40, "°C", true);

        var guardado = await Servicio(api).GuardarRegistradoAsync(nuevo);

        var cuerpo = Cuerpo(api, "POST", "sensores");
        Assert.Equal(("Luz", 1, "MQTT", "agrosoft/estacion1/luz", 7, 9, 1), (cuerpo.GetProperty("nombre_sensor").GetString(), cuerpo.GetProperty("tipo_sensor_id").GetInt32(),
            cuerpo.GetProperty("protocolo").GetString(), cuerpo.GetProperty("mqtt_topic").GetString(), cuerpo.GetProperty("lote_id").GetInt32(),
            cuerpo.GetProperty("sub_lote_id").GetInt32(), cuerpo.GetProperty("global_config_id").GetInt32()));
        Assert.False(cuerpo.TryGetProperty("cultivoId", out _));
        Assert.False(cuerpo.TryGetProperty("endpoint_url", out _));
        Assert.Equal("5", guardado.Id);
    }

    [Fact]
    public async Task Editar_desde_el_detalle_busca_el_sensor_por_codigo()
    {
        var api = ApiBase().Responder("PATCH sensores/3", HttpStatusCode.OK, """{"id":3,"codigo":"TMP-003","nombre":"Temp"}""");
        var editado = new SensorRegistrado(string.Empty, "Temp", "TMP-003", "Temperatura", "Hortalizas", "Lote Norte (Hortalizas)", "Sin sublote", "Tomate", "",
            "MQTT", "agrosoft/estacion1/temperatura", "", "", 18, 32, "°C", true);

        await Servicio(api).GuardarRegistradoAsync(editado);

        var cuerpo = Cuerpo(api, "PATCH", "sensores/3");
        Assert.Equal((32, 2), (cuerpo.GetProperty("valor_maximo_sensor").GetInt32(), cuerpo.GetProperty("cultivoId").GetInt32()));
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task Un_tipo_o_un_lote_que_no_existe_se_rechaza_sin_enviar()
    {
        var api = ApiBase();
        var servicio = Servicio(api);
        var base_ = new SensorRegistrado(string.Empty, "X", "X-1", "Presión", "Hortalizas", "Lote Norte", "Sin sublote", "Sin cultivo", "",
            "MQTT", "t", "", "", 0, 1, "hPa", true);

        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.GuardarRegistradoAsync(base_));
        await Assert.ThrowsAsync<ServicioDatosException>(() => servicio.GuardarRegistradoAsync(base_ with { Tipo = "Temperatura", Lote = "Lote Sur" }));
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo != HttpMethod.Get);
    }

    [Fact]
    public async Task Desconectar_envia_solo_activo()
    {
        var api = ApiBase().Responder("PATCH sensores/3", HttpStatusCode.OK, """{"id":3,"nombre":"Temp","activo":false}""");
        var servicio = Servicio(api);
        var temp = (await servicio.ObtenerSensoresAsync())[0];

        var resultado = await servicio.GuardarSensorAsync(temp with { Estado = EstadoSensor.Desconectado });

        Assert.Equal("""{"activo":false}""", api.Solicitudes.Last().Cuerpo);
        Assert.Equal("Desconectado", resultado.Actualizado);
    }

    [Fact]
    public async Task Historico_promedia_bloques_de_3_horas_y_recientes_van_de_la_mas_nueva()
    {
        var api = ApiBase().Responder("GET sensores/3/lecturas", HttpStatusCode.OK, """
            [{"id":1,"fecha":"2026-12-04T06:10:00-05:00","valor":20},{"id":2,"fecha":"2026-12-04T06:20:00-05:00","valor":22},
             {"id":3,"fecha":"2026-12-04T09:30:00-05:00","valor":25}]
            """);
        var servicio = Servicio(api);

        var historico = await servicio.ObtenerHistoricoAsync("3");
        var recientes = await servicio.ObtenerLecturasRecientesAsync("3");

        Assert.Equal([21.0, 25.0], historico.Select(p => p.Valor));
        Assert.Equal([25.0, 22.0, 20.0], recientes.Select(l => l.Valor));
        Assert.Contains(api.Solicitudes, s => s.Ruta == "sensores/3/lecturas");
    }

    [Fact]
    public async Task Alertas_con_valor_umbral_y_unidad()
    {
        var api = ApiBase().Responder("GET sensor-alertas", HttpStatusCode.OK, """
            [{"id":1,"fecha":"2026-12-04T14:00:00Z","sensor":"Temperatura estación","lote":"Lote Norte","sublote":null,"valor":31.5,"umbral":30,
              "unidad":"°C","tipo":"Exceso","notificadoA":null,"activa":true}]
            """);

        var alerta = Assert.Single(await Servicio(api).ObtenerAlertasAsync());

        Assert.Equal(("Lote Norte", "—", "31,5 °C", "30 °C", "Exceso", "—", true),
            (alerta.Lote, alerta.Sublote, alerta.Medido, alerta.Umbral, alerta.Tipo, alerta.NotificadoA, alerta.Activa));
    }

    [Fact]
    public async Task El_aprendiz_sin_permiso_de_tipos_ve_los_tipos_de_sus_sensores()
    {
        var api = ApiBase().Responder("GET tipos-sensores", HttpStatusCode.Forbidden, """{"statusCode":403,"message":"Forbidden"}""");

        var tipos = await Servicio(api).ObtenerTiposAsync();

        Assert.Equal(["Temperatura", "Humedad del suelo"], tipos.Select(t => t.Nombre));
    }

    [Fact]
    public async Task Guardar_un_tipo_existente_lo_actualiza()
    {
        var api = ApiBase().Responder("PATCH tipos-sensores/1", HttpStatusCode.OK, """{"id":1,"nombre":"Temperatura"}""");

        await Servicio(api).GuardarTipoAsync(new TipoSensor(string.Empty, "temperatura", "°C", 2, 5, "Sin descripción"));

        var cuerpo = Cuerpo(api, "PATCH", "tipos-sensores/1");
        Assert.Equal((2, 5), (cuerpo.GetProperty("decimales").GetInt32(), cuerpo.GetProperty("ttl_minutos").GetInt32()));
        Assert.False(cuerpo.TryGetProperty("descripcion", out _));
    }

    [Fact]
    public async Task La_conexion_se_lee_y_se_guarda_sin_reenviar_la_contrasena()
    {
        var api = ApiBase().Responder("PATCH iot-global-config/1", HttpStatusCode.OK, Configs[1..^1]);
        var servicio = Servicio(api);

        var conexion = await servicio.ObtenerConexionAsync();
        Assert.Equal(("EMQX", 8883, "Lote Norte (Hortalizas)", "Sin sublote", true), (conexion.Nombre, conexion.Puerto, conexion.Lote, conexion.Sublote, conexion.TieneContrasena));

        await servicio.GuardarConexionAsync(conexion);
        Assert.False(Cuerpo(api, "PATCH", "iot-global-config/1").TryGetProperty("password", out _));

        await servicio.GuardarConexionAsync(conexion with { NuevaContrasena = "secreta" });
        var cuerpo = Cuerpo(api, "PATCH", "iot-global-config/1");
        Assert.Equal(("secreta", 7), (cuerpo.GetProperty("password").GetString(), cuerpo.GetProperty("lote_id").GetInt32()));
    }

    [Fact]
    public async Task Probar_conexion_usa_el_backend()
    {
        var api = ApiBase().Responder("POST iot-global-config/probar", HttpStatusCode.Created, """{"ok":false,"mensaje":"No hubo respuesta del broker en 3 segundos."}""");

        var r = await Servicio(api).ProbarConexionAsync("broker.local", 8883);

        Assert.Equal((false, "No hubo respuesta del broker en 3 segundos."), (r.Correcta, r.Mensaje));
    }

    [Fact]
    public async Task Las_opciones_vienen_de_tipos_conexiones_y_territorio()
    {
        var o = await Servicio(ApiBase()).ObtenerOpcionesAsync();

        Assert.Equal(["Humedad del suelo (%)", "Temperatura (°C)"], o.Tipos);
        Assert.Equal(["EMQX"], o.Configuraciones);
        Assert.Equal(["Lote Norte (Hortalizas)"], o.Lotes);
        Assert.Equal(["Sin sublote", "Sublote 1A"], o.Sublotes);
        Assert.Equal(["Tomate", "Sin cultivo"], o.Cultivos);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    [Fact]
    public async Task El_sensor_trae_la_hora_de_su_ultima_lectura()
    {
        var lista = await Servicio(ApiBase()).ObtenerSensoresAsync();

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 14, 59, 52, TimeSpan.Zero), lista[0].UltimaLectura);
    }

    [Fact]
    public async Task El_estado_del_broker_sale_del_puente_de_la_conexion_principal()
    {
        var api = ApiBase().Responder("GET iot-global-config/1/estado", HttpStatusCode.OK,
            """{"conectado":true,"broker":"mqtts://x:8883","mensajes_ultimo_minuto":6,"ultimo_mensaje":"2026-12-04T14:59:55Z","sensores_escuchando":12,"sensores_total":12,"error":null}""");

        var estado = await Servicio(api).ObtenerEstadoBrokerAsync();

        Assert.Equal(new EstadoBroker(true, "Internet (TLS)", 12, 12, 6, new DateTimeOffset(2026, 12, 4, 14, 59, 55, TimeSpan.Zero)), estado);
    }

    [Theory]
    [InlineData("192.168.1.10", 1883, "Local (sin internet)")]
    [InlineData("localhost", 1883, "Local (sin internet)")]
    [InlineData("invernadero.local", 1883, "Local (sin internet)")]
    [InlineData("mqtts://10.0.0.5:8883", null, "Local (sin internet)")]
    [InlineData("broker.emqx.io", 1883, "Internet")]
    [InlineData("k85cff4f.aka.eu-central-1.emqxsl.com", 8883, "Internet (TLS)")]
    [InlineData("", 1883, "—")]
    public void La_red_se_deduce_del_broker(string broker, int? puerto, string esperado) =>
        Assert.Equal(esperado, ApiSensoresService.Red(broker, puerto));

    [Fact]
    public async Task Escuchar_devuelve_el_mensaje_recibido()
    {
        var api = ApiBase().Responder("GET iot-global-config/escuchar", HttpStatusCode.OK,
            """{"recibido":true,"topico":"agrosoft/estacion1/datos","mensaje":"{\"temperatura\":24.1}","valor":24.1,"fecha":"2026-12-04T14:59:58Z","motivo":null}""");

        var r = await Servicio(api).EscucharTopicoAsync(" agrosoft/estacion1/temperatura ");

        Assert.Equal((true, "agrosoft/estacion1/datos", "{\"temperatura\":24.1}"), (r.Recibido, r.Topico, r.Mensaje));
        Assert.Single(api.Solicitudes, s => s.Ruta.StartsWith("iot-global-config/escuchar", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Escuchar_sin_mensajes_reintenta_hasta_30_segundos_y_explica_por_que()
    {
        var api = ApiBase().Responder("GET iot-global-config/escuchar", HttpStatusCode.OK,
            """{"recibido":false,"topico":"agrosoft/x","mensaje":null,"valor":null,"fecha":null,"motivo":"No llegó ningún mensaje a ese tópico."}""");

        var r = await Servicio(api).EscucharTopicoAsync("agrosoft/x");

        Assert.Equal((false, "No llegó ningún mensaje a ese tópico."), (r.Recibido, r.Motivo));
        Assert.Equal(3, api.Solicitudes.Count(s => s.Ruta.StartsWith("iot-global-config/escuchar", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Escuchar_un_topico_con_comodines_no_consulta_el_servidor()
    {
        var api = ApiBase();

        var r = await Servicio(api).EscucharTopicoAsync("agrosoft/#");

        Assert.False(r.Recibido);
        Assert.Empty(api.Solicitudes);
    }
}
