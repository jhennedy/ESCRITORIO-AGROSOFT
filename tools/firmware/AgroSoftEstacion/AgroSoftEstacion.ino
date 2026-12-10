/*
  AgroSoft · Estación de sensores (ESP32)

  Cambios respecto a la versión anterior (para conectarla con Agrosoft):
  1. Las lecturas analógicas se convierten a unidades reales antes de publicar:
       suelo -> % de humedad (calibrar SUELO_SECO y SUELO_MOJADO)
       luz   -> lux (TEMT6000)
       uv    -> índice UV aproximado (sensor tipo GUVA-S12SD)
       gas   -> % de la escala del MQ2 (sin calibrar a ppm)
     Los valores crudos siguen en el JSON como suelo_adc, gas_adc, uv_adc y luz_adc, para calibrar.
  2. Se publica cada 10 s (antes cada 2,5 s). La pantalla sigue actualizándose cada 2,5 s.
     El backend guarda como máximo una lectura por minuto por sensor (o de inmediato si sale del rango).
  3. Nada más cambia: WiFiManager, el portal, TLS con EMQX y el estado online/offline siguen igual.
  4. (2026-12-04) Varias redes WiFi: la placa recuerda hasta 5 y se conecta sola a la que tenga mejor señal
     donde esté. Cada red se escribe UNA vez en el portal; el portal solo se abre si no encuentra ninguna conocida
     (o con el botón). La red que ya estaba guardada se pasa sola a la lista.

  El backend de Agrosoft escucha "<tema>/datos" y reparte cada clave del JSON al sensor registrado con el tópico
  "<tema>/<clave>". Con el tema por defecto, los sensores se registran en Agrosoft con estos tópicos:
    agrosoft/estacion1/temperatura   (°C)
    agrosoft/estacion1/humedad       (%)
    agrosoft/estacion1/suelo         (%)
    agrosoft/estacion1/gas           (%)
    agrosoft/estacion1/uv            (índice)
    agrosoft/estacion1/luz           (lux)

  EMQX Cloud Serverless exige usuario y contraseña: créalos en la consola de EMQX (Access Control > Authentication)
  y escríbelos en el portal de la placa (red "AgroSoft-Config"), no en este archivo.
*/

#include <Wire.h>
#include <WiFi.h>
#include <WiFiMulti.h>
#include <WiFiClientSecure.h>
#include <WiFiManager.h>
#include <PubSubClient.h>
#include <Preferences.h>
#include <DHT.h>
#include <RTClib.h>
#include <time.h>
#include <LiquidCrystal_I2C.h>

// Pines de los sensores
#define MQ2 A0
#define YL69 A1
#define UV A2
#define TEMT6000 A3
#define DHTPIN D12
#define DHTTYPE DHT22

// Boton para abrir el portal de configuracion (entre el pin y GND)
#define BOTON_CONFIG D2

// ---------------------------------------------------------------
// Calibracion (ajustar con la placa real)
// ---------------------------------------------------------------
// Humedad del suelo (YL69): lectura ADC con la sonda al aire (seca) y dentro de agua (mojada).
// Para calibrar: mira "suelo_adc" en el monitor serie con la sonda seca y luego en un vaso con agua.
const int SUELO_SECO = 4095;
const int SUELO_MOJADO = 1500;

// TEMT6000: resistencia de carga del modulo (10 kOhm) y ~2 lux por microamperio.
const float LUZ_RESISTENCIA_OHM = 10000.0;
const float LUZ_LUX_POR_UA = 2.0;

// UV (GUVA-S12SD y similares): el indice UV es aproximadamente la tension de salida / 0,1 V.
const float UV_VOLTIOS_POR_INDICE = 0.1;

// Datos del punto de acceso de configuracion
const char* AP_NOMBRE = "AgroSoft-Config";
const char* AP_CLAVE = "Agrosft321!";  // minimo 8 caracteres

// Configuracion de dispositivos
DHT dht(DHTPIN, DHTTYPE);
RTC_DS3231 rtc;
LiquidCrystal_I2C lcd(0x27, 20, 4);

// WiFi y MQTT
WiFiManager wm;
WiFiClient clienteWiFi;          // puerto 1883 (sin cifrar)
WiFiClientSecure clienteSeguro;  // puerto 8883 (TLS)
PubSubClient mqtt;
Preferences prefs;

// Redes WiFi conocidas: la placa se conecta sola a la de mejor señal entre las que estén al alcance
const int MAX_REDES = 5;
char redesSsid[MAX_REDES][33];
char redesClave[MAX_REDES][65];
WiFiMulti* wifiMulti = nullptr;

/*
  Certificado CA de EMQX (solo para el puerto 8883): DigiCert Global Root G2.
  Si lo dejas vacio, la conexion igual va cifrada, pero la placa no verifica la identidad del servidor.
*/
const char* CA_EMQX = R"EOF(
-----BEGIN CERTIFICATE-----
MIIDjjCCAnagAwIBAgIQAzrx5qcRqaC7KGSxHQn65TANBgkqhkiG9w0BAQsFADBh
MQswCQYDVQQGEwJVUzEVMBMGA1UEChMMRGlnaUNlcnQgSW5jMRkwFwYDVQQLExB3
d3cuZGlnaWNlcnQuY29tMSAwHgYDVQQDExdEaWdpQ2VydCBHbG9iYWwgUm9vdCBH
MjAeFw0xMzA4MDExMjAwMDBaFw0zODAxMTUxMjAwMDBaMGExCzAJBgNVBAYTAlVT
MRUwEwYDVQQKEwxEaWdpQ2VydCBJbmMxGTAXBgNVBAsTEHd3dy5kaWdpY2VydC5j
b20xIDAeBgNVBAMTF0RpZ2lDZXJ0IEdsb2JhbCBSb290IEcyMIIBIjANBgkqhkiG
9w0BAQEFAAOCAQ8AMIIBCgKCAQEAuzfNNNx7a8myaJCtSnX/RrohCgiN9RlUyfuI
2/Ou8jqJkTx65qsGGmvPrC3oXgkkRLpimn7Wo6h+4FR1IAWsULecYxpsMNzaHxmx
1x7e/dfgy5SDN67sH0NO3Xss0r0upS/kqbitOtSZpLYl6ZtrAGCSYP9PIUkY92eQ
q2EGnI/yuum06ZIya7XzV+hdG82MHauVBJVJ8zUtluNJbd134/tJS7SsVQepj5Wz
tCO7TG1F8PapspUwtP1MVYwnSlcUfIKdzXOS0xZKBgyMUNGPHgm+F6HmIcr9g+UQ
vIOlCsRnKPZzFBQ9RnbDhxSJITRNrw9FDKZJobq7nMWxM4MphQIDAQABo0IwQDAP
BgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwIBhjAdBgNVHQ4EFgQUTiJUIBiV
5uNu5g/6+rkS7QYXjzkwDQYJKoZIhvcNAQELBQADggEBAGBnKJRvDkhj6zHd6mcY
1Yl9PMWLSn/pvtsrF9+wX3N3KjITOYFnQoQj8kVnNeyIv/iPsGEMNKSuIEyExtv4
NeF22d+mQrvHRAiGfzZ0JFrabA0UWTW98kndth/Jsw1HKj2ZL7tcu7XUIOGZX1NG
Fdtom/DzMNU+MeKNhJ7jitralj41E6Vf8PlwUHBHQRFXGU7Aj64GxJUTFy8bJZ91
8rGOmaFvE7FBcf6IKshPECBV1/MUReXgRPTqh5Uykw7+U0b6LJ3/iyK5S9kJRaTe
pLiaWN0bfVKfjllDiIGknibVb63dDcY3fe0Dkhvld1927jyNxF1WW6LZZm6zNTfl
MrY=
-----END CERTIFICATE-----
)EOF";

// Configuracion MQTT (valores por defecto, se cambian en el portal)
char mqttServidor[64] = "k85cff4f.aka.eu-central-1.emqxsl.com";
char mqttPuerto[6] = "8883";
char mqttUsuario[32] = "";
char mqttClave[32] = "";
char mqttTema[40] = "agrosoft/estacion1";

// Campos extra que aparecen en el portal WiFi
WiFiManagerParameter paramServidor("servidor", "Servidor EMQX", "", 64);
WiFiManagerParameter paramPuerto("puerto", "Puerto (1883 o 8883 TLS)", "", 6);
WiFiManagerParameter paramUsuario("usuario", "Usuario MQTT", "", 32);
WiFiManagerParameter paramClave("clave", "Clave MQTT", "", 32, "type='password'");
WiFiManagerParameter paramTema("tema", "Tema base (ej: agrosoft/estacion1)", "", 40);

bool guardarConfig = false;

char idCliente[32];
char temaDatos[64];
char temaEstado[64];

// Lecturas crudas
float temperatura;
float humedad;

int gas;
int suelo;
int radiacionUV;
int luminosidad;

// Lecturas convertidas (lo que se publica)
int sueloPct;
float gasPct;
float indiceUV;
float luzLux;

int pantalla = 0;

bool relojDisponible = false;

// Hora por internet (NTP): pone en hora el DS3231 al tener WiFi y luego cada 6 h
const char* ZONA_HORARIA = "<-05>5";  // Colombia, UTC-5 sin horario de verano
bool ntpIniciado = false;
unsigned long tiempoSincronizacion = 0;
bool relojSincronizado = false;
const unsigned long intervaloSincronizacion = 6UL * 60UL * 60UL * 1000UL;
const unsigned long intervaloReintentoHora = 30000;

// Redes que bloquean el puerto de EMQX: tras varios fallos de red seguidos se pasa a otra red conocida
int fallosRedMqtt = 0;
const int fallosParaCambiarRed = 6;  // 6 intentos cada 5 s = 30 s

unsigned long tiempoPantalla = 0;
unsigned long tiempoLectura = 0;
unsigned long tiempoPublicacion = 0;
unsigned long tiempoReintentoWiFi = 0;
unsigned long tiempoReintentoMQTT = 0;
unsigned long inicioPulsacion = 0;

// Intervalos
const unsigned long intervaloPantalla = 4000;
const unsigned long intervaloLectura = 2500;
const unsigned long intervaloPublicacion = 10000;
const unsigned long intervaloReintentoWiFi = 15000;
const unsigned long esperaRedArranque = 15000;   // buscar redes conocidas al encender
const unsigned long esperaRedReintento = 8000;   // buscar redes conocidas cuando se pierde la conexion
const unsigned long intervaloReintentoMQTT = 5000;
const unsigned long tiempoBotonPortal = 3000;

// ---------------------------------------------------------------
// Configuracion guardada en memoria
// ---------------------------------------------------------------
void cargarConfig() {
  prefs.begin("agrosoft", true);
  strlcpy(mqttServidor, prefs.getString("servidor", mqttServidor).c_str(), sizeof(mqttServidor));
  strlcpy(mqttPuerto, prefs.getString("puerto", mqttPuerto).c_str(), sizeof(mqttPuerto));
  strlcpy(mqttUsuario, prefs.getString("usuario", mqttUsuario).c_str(), sizeof(mqttUsuario));
  strlcpy(mqttClave, prefs.getString("clave", mqttClave).c_str(), sizeof(mqttClave));
  strlcpy(mqttTema, prefs.getString("tema", mqttTema).c_str(), sizeof(mqttTema));
  prefs.end();
}

void guardarConfigEnMemoria() {
  prefs.begin("agrosoft", false);
  prefs.putString("servidor", mqttServidor);
  prefs.putString("puerto", mqttPuerto);
  prefs.putString("usuario", mqttUsuario);
  prefs.putString("clave", mqttClave);
  prefs.putString("tema", mqttTema);
  prefs.end();
  Serial.println("Configuracion MQTT guardada");
}

void alGuardarConfig() {
  guardarConfig = true;
}

// Se ejecuta cuando se abre el portal: muestra instrucciones en la LCD
void alAbrirPortal(WiFiManager* gestor) {
  lcd.clear();
  lcd.setCursor(0, 0);
  lcd.print("CONFIGURAR WIFI");
  lcd.setCursor(0, 1);
  lcd.print("Red: ");
  lcd.print(AP_NOMBRE);
  lcd.setCursor(0, 2);
  lcd.print("Clave: ");
  lcd.print(AP_CLAVE);
  lcd.setCursor(0, 3);
  lcd.print("Web: 192.168.4.1");

  Serial.println("Portal de configuracion abierto");
}

// ---------------------------------------------------------------
// Redes WiFi conocidas (guardadas en memoria, hasta MAX_REDES)
// ---------------------------------------------------------------
int contarRedes() {
  int total = 0;
  for (int i = 0; i < MAX_REDES; i++) {
    if (redesSsid[i][0] != '\0') total++;
  }
  return total;
}

void guardarRedes() {
  char clave[4];
  prefs.begin("redes", false);
  for (int i = 0; i < MAX_REDES; i++) {
    snprintf(clave, sizeof(clave), "s%d", i);
    prefs.putString(clave, redesSsid[i]);
    snprintf(clave, sizeof(clave), "c%d", i);
    prefs.putString(clave, redesClave[i]);
  }
  prefs.end();
}

// WiFiMulti no permite quitar redes: se vuelve a crear con la lista actual
void prepararWiFiMulti() {
  delete wifiMulti;
  wifiMulti = new WiFiMulti();
  for (int i = 0; i < MAX_REDES; i++) {
    if (redesSsid[i][0] != '\0') {
      wifiMulti->addAP(redesSsid[i], redesClave[i][0] != '\0' ? redesClave[i] : NULL);
    }
  }
}

void mostrarRedesSerie() {
  Serial.println("--- Redes WiFi conocidas ---");
  for (int i = 0; i < MAX_REDES; i++) {
    if (redesSsid[i][0] == '\0') continue;
    Serial.print(i + 1); Serial.print(". "); Serial.print(redesSsid[i]);
    if (WiFi.status() == WL_CONNECTED && WiFi.SSID() == redesSsid[i]) Serial.print("  (conectada)");
    Serial.println();
  }
  if (contarRedes() == 0) Serial.println("(ninguna: se agregan desde el portal)");
}

// Pone la red de primera en la lista (la mas reciente). Si ya hay MAX_REDES, se olvida la usada hace mas tiempo.
void recordarRed(const char* ssid, const char* clave) {
  if (ssid == NULL || ssid[0] == '\0') return;
  if (strcmp(redesSsid[0], ssid) == 0 && strcmp(redesClave[0], clave) == 0) return;  // sin cambios

  char nuevasSsid[MAX_REDES][33];
  char nuevasClave[MAX_REDES][65];
  memset(nuevasSsid, 0, sizeof(nuevasSsid));
  memset(nuevasClave, 0, sizeof(nuevasClave));
  strlcpy(nuevasSsid[0], ssid, sizeof(nuevasSsid[0]));
  strlcpy(nuevasClave[0], clave, sizeof(nuevasClave[0]));

  int n = 1;
  for (int i = 0; i < MAX_REDES && n < MAX_REDES; i++) {
    if (redesSsid[i][0] == '\0' || strcmp(redesSsid[i], ssid) == 0) continue;
    strlcpy(nuevasSsid[n], redesSsid[i], sizeof(nuevasSsid[n]));
    strlcpy(nuevasClave[n], redesClave[i], sizeof(nuevasClave[n]));
    n++;
  }

  memcpy(redesSsid, nuevasSsid, sizeof(redesSsid));
  memcpy(redesClave, nuevasClave, sizeof(redesClave));
  guardarRedes();
  prepararWiFiMulti();
  Serial.print("Red recordada: ");
  Serial.println(ssid);
}

void olvidarRed(int numero) {
  int i = numero - 1;
  if (i < 0 || i >= MAX_REDES || redesSsid[i][0] == '\0') {
    Serial.println("Numero de red no valido. Escribe 'redes' para ver la lista.");
    return;
  }
  Serial.print("Red olvidada: ");
  Serial.println(redesSsid[i]);
  for (int j = i; j < MAX_REDES - 1; j++) {
    strlcpy(redesSsid[j], redesSsid[j + 1], sizeof(redesSsid[j]));
    strlcpy(redesClave[j], redesClave[j + 1], sizeof(redesClave[j]));
  }
  redesSsid[MAX_REDES - 1][0] = '\0';
  redesClave[MAX_REDES - 1][0] = '\0';
  guardarRedes();
  prepararWiFiMulti();
}

void cargarRedes() {
  memset(redesSsid, 0, sizeof(redesSsid));
  memset(redesClave, 0, sizeof(redesClave));
  char clave[4];
  prefs.begin("redes", true);
  for (int i = 0; i < MAX_REDES; i++) {
    snprintf(clave, sizeof(clave), "s%d", i);
    strlcpy(redesSsid[i], prefs.getString(clave, "").c_str(), sizeof(redesSsid[i]));
    snprintf(clave, sizeof(clave), "c%d", i);
    strlcpy(redesClave[i], prefs.getString(clave, "").c_str(), sizeof(redesClave[i]));
  }
  prefs.end();

  // Primera vez con este firmware: se pasa a la lista la red que guardo WiFiManager antes
  if (contarRedes() == 0 && wm.getWiFiIsSaved()) {
    String ssid = wm.getWiFiSSID();
    String pass = wm.getWiFiPass();
    recordarRed(ssid.c_str(), pass.c_str());
  }

  prepararWiFiMulti();
  mostrarRedesSerie();
}

// Busca las redes conocidas al alcance y se conecta a la de mejor señal
bool conectarRedConocida(unsigned long espera) {
  if (contarRedes() == 0) return false;
  Serial.println("Buscando redes WiFi conocidas...");
  return wifiMulti->run(espera) == WL_CONNECTED;
}

// La red actual no deja llegar a EMQX: se conecta a otra red conocida que este al alcance (la de mejor señal)
bool cambiarAOtraRed() {
  String actual = WiFi.SSID();
  int encontradas = WiFi.scanNetworks();
  int mejor = -1;
  int mejorSenal = -1000;
  for (int i = 0; i < MAX_REDES; i++) {
    if (redesSsid[i][0] == '\0' || actual == redesSsid[i]) continue;
    for (int j = 0; j < encontradas; j++) {
      if (WiFi.SSID(j) == redesSsid[i] && WiFi.RSSI(j) > mejorSenal) {
        mejor = i;
        mejorSenal = WiFi.RSSI(j);
      }
    }
  }
  WiFi.scanDelete();

  if (mejor < 0) {
    Serial.print("La red ");
    Serial.print(actual);
    Serial.println(" no deja llegar a EMQX y no hay otra red conocida al alcance");
    return false;
  }

  Serial.print("La red ");
  Serial.print(actual);
  Serial.print(" no deja llegar a EMQX: cambiando a ");
  Serial.println(redesSsid[mejor]);

  WiFi.disconnect();
  WiFi.begin(redesSsid[mejor], redesClave[mejor][0] != '\0' ? redesClave[mejor] : NULL);
  unsigned long limite = millis() + 12000;
  while (WiFi.status() != WL_CONNECTED && millis() < limite) {
    delay(200);
  }

  if (WiFi.status() == WL_CONNECTED) {
    Serial.print("WiFi conectado: ");
    Serial.println(WiFi.SSID());
    return true;
  }

  Serial.println("No se pudo conectar; vuelve a la red de mejor señal");
  conectarRedConocida(esperaRedReintento);
  return false;
}

// ---------------------------------------------------------------
// WiFi
// ---------------------------------------------------------------
void configurarWiFi(bool forzarPortal) {

  // Mostrar en el portal los valores actuales
  paramServidor.setValue(mqttServidor, sizeof(mqttServidor));
  paramPuerto.setValue(mqttPuerto, sizeof(mqttPuerto));
  paramUsuario.setValue(mqttUsuario, sizeof(mqttUsuario));
  paramClave.setValue(mqttClave, sizeof(mqttClave));
  paramTema.setValue(mqttTema, sizeof(mqttTema));

  guardarConfig = false;

  lcd.clear();
  lcd.setCursor(0, 0);
  lcd.print("Conectando WiFi...");

  bool conectado = false;

  if (!forzarPortal) {
    // Se conecta sola a cualquiera de las redes conocidas que este al alcance
    conectado = conectarRedConocida(esperaRedArranque);
  }

  if (!conectado) {
    // Ninguna red conocida aqui (o boton): el portal agrega la red nueva a la lista
    Serial.println(forzarPortal ? "Portal: pedido (boton D2 o comando)" : "Portal: no se encontro ninguna red conocida");
    conectado = wm.startConfigPortal(AP_NOMBRE, AP_CLAVE);
  }

  if (conectado) {
    recordarRed(WiFi.SSID().c_str(), WiFi.psk().c_str());
  }

  if (guardarConfig) {
    strlcpy(mqttServidor, paramServidor.getValue(), sizeof(mqttServidor));
    strlcpy(mqttPuerto, paramPuerto.getValue(), sizeof(mqttPuerto));
    strlcpy(mqttUsuario, paramUsuario.getValue(), sizeof(mqttUsuario));
    strlcpy(mqttClave, paramClave.getValue(), sizeof(mqttClave));
    strlcpy(mqttTema, paramTema.getValue(), sizeof(mqttTema));
    guardarConfigEnMemoria();
  }

  lcd.clear();
  lcd.setCursor(0, 0);

  if (conectado) {
    Serial.print("WiFi conectado: ");
    Serial.println(WiFi.SSID());
    Serial.print("IP: ");
    Serial.println(WiFi.localIP());

    lcd.print("WiFi conectado");
    lcd.setCursor(0, 1);
    lcd.print(WiFi.SSID().substring(0, 20));
    lcd.setCursor(0, 2);
    lcd.print(WiFi.localIP());
  } else {
    // Sin WiFi la estacion sigue funcionando y reintenta despues
    Serial.println("Sin WiFi, se continua en modo local");
    lcd.print("Sin WiFi");
    lcd.setCursor(0, 1);
    lcd.print("Modo local");
  }

  delay(1500);
}

void abrirPortalConfig() {
  mqtt.disconnect();
  configurarWiFi(true);
  configurarMQTT();
  mostrarPantalla();
}

// ---------------------------------------------------------------
// MQTT
// ---------------------------------------------------------------
void configurarMQTT() {
  int puerto = atoi(mqttPuerto);

  // Puerto 8883 = conexion cifrada (obligatoria en EMQX Cloud Serverless)
  if (puerto == 8883) {
    if (strlen(CA_EMQX) > 10) {
      clienteSeguro.setCACert(CA_EMQX);
      Serial.println("MQTT con TLS (verificando certificado)");
    } else {
      clienteSeguro.setInsecure();
      Serial.println("MQTT con TLS (sin verificar certificado)");
    }
    mqtt.setClient(clienteSeguro);
  } else {
    mqtt.setClient(clienteWiFi);
  }

  mqtt.setServer(mqttServidor, puerto);
  mqtt.setBufferSize(512);
  mqtt.setSocketTimeout(5);

  snprintf(temaDatos, sizeof(temaDatos), "%s/datos", mqttTema);
  snprintf(temaEstado, sizeof(temaEstado), "%s/estado", mqttTema);
}

bool conectarMQTT() {

  const char* usuario = strlen(mqttUsuario) > 0 ? mqttUsuario : NULL;
  const char* clave = strlen(mqttClave) > 0 ? mqttClave : NULL;

  Serial.print("Conectando a MQTT ");
  Serial.print(mqttServidor);
  Serial.print(":");
  Serial.println(mqttPuerto);

  // "offline" se publica solo si la placa se desconecta (mensaje de ultima voluntad)
  bool ok = mqtt.connect(idCliente, usuario, clave,
                         temaEstado, 1, true, "offline");

  if (ok) {
    fallosRedMqtt = 0;
    Serial.println("MQTT conectado");
    mqtt.publish(temaEstado, "online", true);
  } else {
    // 4 o 5 = usuario o clave incorrectos (EMQX Cloud los exige)
    Serial.print("Fallo MQTT, codigo: ");
    Serial.println(mqtt.state());
    if (atoi(mqttPuerto) == 8883) {
      char detalle[100];
      if (clienteSeguro.lastError(detalle, sizeof(detalle)) != 0) {
        Serial.print("Detalle TLS: ");
        Serial.println(detalle);
      }
    }
    // -2 = no se pudo abrir la conexion, -4 = sin respuesta: la red no deja llegar al broker
    // (4 o 5 son usuario/clave y cambiar de red no lo arregla)
    fallosRedMqtt = (mqtt.state() == -2 || mqtt.state() == -4) ? fallosRedMqtt + 1 : 0;
  }

  return ok;
}

// Pone en hora el DS3231 con NTP sin bloquear: si la red bloquea NTP, la placa sigue con la hora del DS3231
void sincronizarHora(unsigned long tiempoActual) {
  if (!relojDisponible) {
    return;
  }

  unsigned long espera = relojSincronizado ? intervaloSincronizacion : intervaloReintentoHora;
  if (ntpIniciado && tiempoActual - tiempoSincronizacion < espera) {
    return;
  }

  if (!ntpIniciado) {
    configTzTime(ZONA_HORARIA, "pool.ntp.org", "time.google.com", "time.cloudflare.com");
    ntpIniciado = true;
    tiempoSincronizacion = tiempoActual;
    return;  // la respuesta del servidor llega en segundo plano
  }

  tiempoSincronizacion = tiempoActual;
  struct tm local;
  if (getLocalTime(&local, 0) && local.tm_year + 1900 >= 2025) {
    rtc.adjust(DateTime(local.tm_year + 1900, local.tm_mon + 1, local.tm_mday, local.tm_hour, local.tm_min, local.tm_sec));
    relojSincronizado = true;
    Serial.print("Hora sincronizada por NTP: ");
    Serial.println(rtc.now().timestamp());
    return;
  }

  // Respaldo para redes que bloquean NTP (puerto 123): la hora del encabezado "Date" de una pagina web (puerto 80)
  if (horaPorHttp()) {
    relojSincronizado = true;
    Serial.print("Hora sincronizada por HTTP: ");
    Serial.println(rtc.now().timestamp());
  } else {
    Serial.println("Hora: sin respuesta de NTP ni HTTP, sigue la del DS3231");
  }
}

// Lee "Date: Wed, 09 Dec 2026 23:08:40 GMT" de una respuesta HTTP y pone el DS3231 en hora de Colombia
bool horaPorHttp() {
  WiFiClient web;
  web.setTimeout(3000);
  if (!web.connect("www.google.com", 80)) {
    return false;
  }

  web.print("HEAD / HTTP/1.1\r\nHost: www.google.com\r\nConnection: close\r\n\r\n");
  unsigned long limite = millis() + 3000;
  bool ok = false;
  while (millis() < limite && (web.connected() || web.available())) {
    if (!web.available()) {
      delay(10);
      continue;
    }

    String linea = web.readStringUntil('\n');
    if (linea.length() <= 1) {
      break;  // fin de los encabezados
    }

    if (!linea.startsWith("Date:") && !linea.startsWith("date:")) {
      continue;
    }

    int dia, anio, hora, minuto, segundo;
    char mesTexto[4];
    if (sscanf(linea.c_str() + 5, " %*3s, %d %3s %d %d:%d:%d", &dia, mesTexto, &anio, &hora, &minuto, &segundo) == 6) {
      const char* meses = "JanFebMarAprMayJunJulAugSepOctNovDec";
      const char* encontrado = strstr(meses, mesTexto);
      if (encontrado != nullptr && anio >= 2025) {
        DateTime utc(anio, (encontrado - meses) / 3 + 1, dia, hora, minuto, segundo);
        rtc.adjust(utc - TimeSpan(0, 5, 0, 0));  // Colombia = UTC-5
        ok = true;
      }
    }
    break;
  }

  web.stop();
  return ok;
}

// Mantiene WiFi y MQTT conectados sin bloquear el resto del programa
void gestionarConexiones(unsigned long tiempoActual) {

  if (WiFi.status() != WL_CONNECTED) {
    if (tiempoActual - tiempoReintentoWiFi >= intervaloReintentoWiFi) {
      // Si la estacion cambio de lugar, se conecta sola a otra red conocida
      if (conectarRedConocida(esperaRedReintento)) {
        Serial.print("WiFi conectado: ");
        Serial.println(WiFi.SSID());
        tiempoReintentoMQTT = 0;  // reconecta MQTT de inmediato
      }
      tiempoReintentoWiFi = millis();
    }
    return;
  }

  sincronizarHora(tiempoActual);

  if (!mqtt.connected()) {
    if (tiempoActual - tiempoReintentoMQTT >= intervaloReintentoMQTT) {
      tiempoReintentoMQTT = tiempoActual;
      if (!conectarMQTT() && fallosRedMqtt >= fallosParaCambiarRed) {
        fallosRedMqtt = 0;
        cambiarAOtraRed();
        tiempoReintentoMQTT = 0;
      }
    }
  } else {
    mqtt.loop();
  }
}

// Agrega al JSON  "clave":valor  o  "clave":null  si el valor no es valido
void agregarNumero(char* json, size_t tam, const char* clave, float valor, int decimales, bool primero) {
  char parte[48];
  if (isnan(valor)) {
    snprintf(parte, sizeof(parte), "%s\"%s\":null", primero ? "" : ",", clave);
  } else {
    snprintf(parte, sizeof(parte), "%s\"%s\":%.*f", primero ? "" : ",", clave, decimales, valor);
  }
  strlcat(json, parte, tam);
}

void publicarDatos() {

  if (!mqtt.connected()) {
    return;
  }

  char json[384] = "{";

  // Valores en unidades reales: las claves coinciden con el final de los topicos de los sensores en Agrosoft
  agregarNumero(json, sizeof(json), "temperatura", temperatura, 1, true);
  agregarNumero(json, sizeof(json), "humedad", humedad, 1, false);
  agregarNumero(json, sizeof(json), "suelo", sueloPct, 0, false);
  agregarNumero(json, sizeof(json), "gas", gasPct, 1, false);
  agregarNumero(json, sizeof(json), "uv", indiceUV, 1, false);
  agregarNumero(json, sizeof(json), "luz", luzLux, 0, false);

  // Valores crudos del ADC, para calibrar
  agregarNumero(json, sizeof(json), "suelo_adc", suelo, 0, false);
  agregarNumero(json, sizeof(json), "gas_adc", gas, 0, false);
  agregarNumero(json, sizeof(json), "uv_adc", radiacionUV, 0, false);
  agregarNumero(json, sizeof(json), "luz_adc", luminosidad, 0, false);
  agregarNumero(json, sizeof(json), "rssi", WiFi.RSSI(), 0, false);

  if (relojDisponible) {
    char fecha[40];
    snprintf(fecha, sizeof(fecha), ",\"fecha\":\"%s\"", rtc.now().timestamp().c_str());
    strlcat(json, fecha, sizeof(json));
  }

  strlcat(json, "}", sizeof(json));

  if (mqtt.publish(temaDatos, json)) {
    Serial.print("Publicado en ");
    Serial.print(temaDatos);
    Serial.print(": ");
    Serial.println(json);
  } else {
    Serial.println("Error al publicar");
  }
}

// ---------------------------------------------------------------
// Sensores y pantalla
// ---------------------------------------------------------------
void leerSensores() {

  temperatura = dht.readTemperature();
  humedad = dht.readHumidity();

  gas = analogRead(MQ2);
  suelo = analogRead(YL69);
  radiacionUV = analogRead(UV);
  luminosidad = analogRead(TEMT6000);

  // Suelo: SECO -> 0 %, MOJADO -> 100 %
  sueloPct = constrain(map(suelo, SUELO_SECO, SUELO_MOJADO, 0, 100), 0, 100);

  // Gas: porcentaje de la escala del ADC (indicador relativo, no ppm)
  gasPct = gas * 100.0 / 4095.0;

  // UV y luz: tension real del pin (analogReadMilliVolts corrige la no linealidad del ADC del ESP32)
  float voltiosUV = analogReadMilliVolts(UV) / 1000.0;
  indiceUV = voltiosUV / UV_VOLTIOS_POR_INDICE;

  float voltiosLuz = analogReadMilliVolts(TEMT6000) / 1000.0;
  float microamperios = voltiosLuz / LUZ_RESISTENCIA_OHM * 1000000.0;
  luzLux = microamperios * LUZ_LUX_POR_UA;

  Serial.println("========================");
  Serial.println("       AGROSOFT");
  Serial.println("========================");

  Serial.print("Temperatura: ");
  Serial.print(temperatura);
  Serial.println(" C");

  Serial.print("Humedad del aire: ");
  Serial.print(humedad);
  Serial.println(" %");

  Serial.print("Humedad suelo: ");
  Serial.print(sueloPct);
  Serial.print(" % (ADC ");
  Serial.print(suelo);
  Serial.println(")");

  Serial.print("Gas: ");
  Serial.print(gasPct, 1);
  Serial.print(" % (ADC ");
  Serial.print(gas);
  Serial.println(")");

  Serial.print("Indice UV: ");
  Serial.print(indiceUV, 1);
  Serial.print(" (ADC ");
  Serial.print(radiacionUV);
  Serial.println(")");

  Serial.print("Luz: ");
  Serial.print(luzLux, 0);
  Serial.print(" lux (ADC ");
  Serial.print(luminosidad);
  Serial.println(")");

  if (relojDisponible) {

    DateTime ahora = rtc.now();

    Serial.print("Fecha y hora: ");
    Serial.println(ahora.timestamp());
  }

  Serial.print("WiFi: ");
  Serial.print(WiFi.status() == WL_CONNECTED ? "OK" : "desconectado");
  Serial.print(" | MQTT: ");
  Serial.println(mqtt.connected() ? "OK" : "desconectado");

  Serial.println("========================");
  Serial.println();
}

void mostrarPantalla() {

  lcd.clear();

  char hora[9];
  char fecha[11];

  if (relojDisponible) {

    DateTime ahora = rtc.now();

    snprintf(hora, sizeof(hora),
             "%02d:%02d:%02d",
             ahora.hour(),
             ahora.minute(),
             ahora.second());

    snprintf(fecha, sizeof(fecha),
             "%02d/%02d/%04d",
             ahora.day(),
             ahora.month(),
             ahora.year());

  } else {

    strcpy(hora, "--:--:--");
    strcpy(fecha, "--/--/----");
  }

  // PANTALLA 1
  if (pantalla == 0) {

    lcd.setCursor(0, 0);
    lcd.print("AGROSOFT  ");
    lcd.print(hora);

    lcd.setCursor(0, 1);
    lcd.print("Temp: ");

    if (isnan(temperatura)) {
      lcd.print("Error");
    } else {
      lcd.print(temperatura, 1);
      lcd.print(" C");
    }

    lcd.setCursor(0, 2);
    lcd.print("Hum. aire: ");

    if (isnan(humedad)) {
      lcd.print("Error");
    } else {
      lcd.print(humedad, 1);
      lcd.print(" %");
    }

    lcd.setCursor(0, 3);
    lcd.print("Hum. suelo: ");
    lcd.print(sueloPct);
    lcd.print(" %");
  }

  // PANTALLA 2
  else if (pantalla == 1) {

    lcd.setCursor(0, 0);
    lcd.print("SENSORES AMBIENTALES");

    lcd.setCursor(0, 1);
    lcd.print("Gas: ");
    lcd.print(gasPct, 1);
    lcd.print(" %");

    lcd.setCursor(0, 2);
    lcd.print("Indice UV: ");
    lcd.print(indiceUV, 1);

    lcd.setCursor(0, 3);
    lcd.print("Luz: ");
    lcd.print(luzLux, 0);
    lcd.print(" lux");
  }

  // PANTALLA 3
  else if (pantalla == 2) {

    lcd.setCursor(6, 0);
    lcd.print("AGROSOFT");

    lcd.setCursor(0, 1);
    lcd.print("Fecha: ");
    lcd.print(fecha);

    lcd.setCursor(0, 2);
    lcd.print("Hora: ");
    lcd.print(hora);

    // Estado de las conexiones
    lcd.setCursor(0, 3);
    lcd.print("WiFi:");
    lcd.print(WiFi.status() == WL_CONNECTED ? "OK" : "--");
    lcd.print("  MQTT:");
    lcd.print(mqtt.connected() ? "OK" : "--");
  }
}

// ---------------------------------------------------------------
void setup() {

  Serial.begin(115200);

  pinMode(BOTON_CONFIG, INPUT_PULLUP);

  // Configuracion I2C
  Wire.begin(A4, A5);
  Wire.setClock(100000);

  // Resolucion analogica
  analogReadResolution(12);

  // Iniciar DHT22
  dht.begin();

  // Iniciar reloj
  relojDisponible = rtc.begin();

  if (!relojDisponible) {

    Serial.println("No se encontro el DS3231");

  } else {

    if (rtc.lostPower()) {

      rtc.adjust(DateTime(F(__DATE__),
                          F(__TIME__)));
    }
  }

  // Iniciar pantalla LCD (antes del WiFi para mostrar el portal)
  lcd.init();
  lcd.backlight();

  lcd.setCursor(6, 0);
  lcd.print("AGROSOFT");

  lcd.setCursor(0, 1);
  lcd.print("Sistema de monitoreo");

  lcd.setCursor(0, 2);
  lcd.print("Iniciando sensores");

  lcd.setCursor(0, 3);
  lcd.print("Espere...");

  delay(2000);

  // Identificador unico para el broker (usa la MAC de la placa)
  uint64_t mac = ESP.getEfuseMac();
  snprintf(idCliente, sizeof(idCliente), "AgroSoft-%04X%08X",
           (uint16_t)(mac >> 32), (uint32_t)mac);

  // Por que arranco la placa (ayuda a detectar caidas de voltaje de las pilas o del USB)
  Serial.print("Motivo del arranque: ");
  switch (esp_reset_reason()) {
    case ESP_RST_POWERON:  Serial.println("encendido"); break;
    case ESP_RST_BROWNOUT: Serial.println("CAIDA DE VOLTAJE (la fuente no da suficiente corriente)"); break;
    case ESP_RST_SW:       Serial.println("reinicio por software (carga de firmware)"); break;
    case ESP_RST_PANIC:    Serial.println("error del programa (panic)"); break;
    case ESP_RST_INT_WDT:
    case ESP_RST_TASK_WDT:
    case ESP_RST_WDT:      Serial.println("watchdog (el programa se trabo)"); break;
    case ESP_RST_EXT:      Serial.println("boton RESET"); break;
    default:               Serial.println((int)esp_reset_reason()); break;
  }
  if (digitalRead(BOTON_CONFIG) == LOW) Serial.println("Aviso: D2 esta en GND al encender");

  // Configuracion WiFi + MQTT
  cargarConfig();

  WiFi.mode(WIFI_STA);
  // La reconexion la maneja WiFiMulti (elige entre todas las redes conocidas, no solo la ultima)
  WiFi.setAutoReconnect(false);
  cargarRedes();

  wm.addParameter(&paramServidor);
  wm.addParameter(&paramPuerto);
  wm.addParameter(&paramUsuario);
  wm.addParameter(&paramClave);
  wm.addParameter(&paramTema);

  wm.setSaveConfigCallback(alGuardarConfig);
  wm.setSaveParamsCallback(alGuardarConfig);
  wm.setAPCallback(alAbrirPortal);
  wm.setConnectTimeout(20);        // segundos para conectar a la red guardada
  wm.setConfigPortalTimeout(180);  // el portal se cierra solo a los 3 minutos

  // Boton presionado al encender = abrir portal directamente
  bool forzarPortal = (digitalRead(BOTON_CONFIG) == LOW);

  configurarWiFi(forzarPortal);
  configurarMQTT();

  if (WiFi.status() == WL_CONNECTED) {
    conectarMQTT();
  }

  leerSensores();
  publicarDatos();
  mostrarPantalla();

  tiempoLectura = millis();
  tiempoPantalla = millis();
  tiempoPublicacion = millis();
}

// ---------------------------------------------------------------
// Comandos por el Monitor serie (115200, "Nueva linea"):
//   config            muestra la configuracion MQTT (sin la clave)
//   usuario <nombre>  cambia el usuario MQTT y reconecta
//   clave <clave>     cambia la clave MQTT y reconecta
//   tema <tema>       cambia el tema base (ej: agrosoft/estacion1)
//   portal            abre el portal de configuracion (igual que el boton) y agrega una red nueva
//   redes             muestra las redes WiFi conocidas (sin las claves)
//   olvidar <numero>  borra una red de la lista (el numero que muestra "redes")
// ---------------------------------------------------------------
char lineaSerie[96];
size_t largoLinea = 0;

void mostrarConfigSerie() {
  Serial.println("--- Configuracion MQTT ---");
  Serial.print("Servidor: "); Serial.print(mqttServidor); Serial.print(":"); Serial.println(mqttPuerto);
  Serial.print("Usuario: ["); Serial.print(mqttUsuario); Serial.println("]");
  Serial.print("Clave: "); Serial.print(strlen(mqttClave)); Serial.println(" caracteres");
  Serial.print("Tema: "); Serial.println(mqttTema);
}

void aplicarCambioMQTT() {
  guardarConfigEnMemoria();
  configurarMQTT();
  mqtt.disconnect();
  tiempoReintentoMQTT = 0;  // reintenta de inmediato
  mostrarConfigSerie();
}

void ejecutarComando(char* linea) {
  // Quita espacios al inicio y al final
  while (*linea == ' ') linea++;
  size_t n = strlen(linea);
  while (n > 0 && (linea[n - 1] == ' ' || linea[n - 1] == '\r')) linea[--n] = '\0';
  if (n == 0) return;

  if (strcmp(linea, "config") == 0) {
    mostrarConfigSerie();
  } else if (strncmp(linea, "usuario ", 8) == 0) {
    strlcpy(mqttUsuario, linea + 8, sizeof(mqttUsuario));
    aplicarCambioMQTT();
  } else if (strncmp(linea, "clave ", 6) == 0) {
    strlcpy(mqttClave, linea + 6, sizeof(mqttClave));
    aplicarCambioMQTT();
  } else if (strncmp(linea, "tema ", 5) == 0) {
    strlcpy(mqttTema, linea + 5, sizeof(mqttTema));
    aplicarCambioMQTT();
  } else if (strcmp(linea, "portal") == 0) {
    Serial.println("Portal: comando 'portal' del Monitor serie");
    abrirPortalConfig();
  } else if (strcmp(linea, "redes") == 0) {
    mostrarRedesSerie();
  } else if (strncmp(linea, "olvidar ", 8) == 0) {
    olvidarRed(atoi(linea + 8));
  } else {
    Serial.println("Comandos: config | usuario <nombre> | clave <clave> | tema <tema> | portal | redes | olvidar <numero>");
  }
}

void leerComandosSerie() {
  while (Serial.available()) {
    char c = Serial.read();
    if (c == '\n') {
      lineaSerie[largoLinea] = '\0';
      ejecutarComando(lineaSerie);
      largoLinea = 0;
    } else if (largoLinea < sizeof(lineaSerie) - 1) {
      lineaSerie[largoLinea++] = c;
    }
  }
}

void loop() {

  unsigned long tiempoActual = millis();

  // Comandos escritos en el Monitor serie
  leerComandosSerie();

  // Mantener WiFi y MQTT
  gestionarConexiones(tiempoActual);

  // Boton mantenido 3 s = abrir portal de configuracion
  if (digitalRead(BOTON_CONFIG) == LOW) {

    if (inicioPulsacion == 0) {
      inicioPulsacion = tiempoActual;
    } else if (tiempoActual - inicioPulsacion >= tiempoBotonPortal) {
      inicioPulsacion = 0;
      Serial.println("Portal: pin D2 en GND durante 3 s");
      abrirPortalConfig();
      tiempoActual = millis();
      tiempoLectura = tiempoActual;
      tiempoPantalla = tiempoActual;
      tiempoPublicacion = tiempoActual;
    }

  } else {
    inicioPulsacion = 0;
  }

  // Actualizar mediciones y pantalla
  if (tiempoActual - tiempoLectura >= intervaloLectura) {

    tiempoLectura = tiempoActual;

    leerSensores();
    mostrarPantalla();
  }

  // Publicar en MQTT
  if (tiempoActual - tiempoPublicacion >= intervaloPublicacion) {

    tiempoPublicacion = tiempoActual;
    publicarDatos();
  }

  // Cambiar de pantalla
  if (tiempoActual - tiempoPantalla >= intervaloPantalla) {

    tiempoPantalla = tiempoActual;

    pantalla++;

    if (pantalla > 2) {
      pantalla = 0;
    }

    mostrarPantalla();
  }
}
