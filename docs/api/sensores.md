# Sensores IoT — contrato con la API y puesta en marcha

Conectado el 2026-12-04. Tiene tres partes:

```
ESP32 (tools/firmware/AgroSoftEstacion) ──MQTT/TLS 8883──► EMQX Cloud ──► puente MQTT del backend ──► sensor_lecturas / sensor_alertas
                                                                                                         │
                                          Escritorio, pantalla Sensores (refresca cada 5 s) ◄── API ─────┘
```

## 1. Escritorio: `ApiSensoresService`

| Pantalla | Endpoint | Permiso |
|---|---|---|
| Monitoreo (tarjetas, resumen, avisos) | `GET /sensores` | `sensores.ver` |
| Detalle: histórico de 24 h (promedio cada 3 h) y lecturas recientes (hasta 50) | `GET /sensores/:id/lecturas?horas=24` | `sensores.ver` |
| Conectar / Desconectar | `PATCH /sensores/:id` `{activo}` | `sensores.gestionar` |
| Eliminar | `DELETE /sensores/:id` | `sensores.gestionar` |
| Registro (crear y editar) | `POST` / `PATCH /sensores` | `sensores.gestionar` |
| Alertas | `GET /sensor-alertas` | `sensores.ver` |
| Tipos | `GET` / `POST` / `PATCH /tipos-sensores` | `sensores.tipos` / `sensores.gestionar` |
| Conexión | `GET` / `POST` / `PATCH /iot-global-config` | `sensores.ver` / `sensores.gestionar` |
| Probar conexión (TCP, 3 s) | `POST /iot-global-config/probar` | `sensores.gestionar` |
| Panel «Estado del broker» (conectado, red, sensores escuchando, mensajes del último minuto, último mensaje) | `GET /iot-global-config/:id/estado` | `sensores.ver` |
| Registrar sensor → «Escuchar tópico» (hasta 3 consultas de 10 s = 30 s) | `GET /iot-global-config/escuchar?topico=…&espera=10` | `sensores.gestionar` |

- Los formularios trabajan con nombres, como en Figma: «Lote Norte (Hortalizas)», «Temperatura (°C)». Al guardar, el servicio los traduce a ids con Territorio, los tipos y las conexiones. Si un tipo, lote, sublote o cultivo no existe, muestra un error y no envía nada.
- Las listas de los formularios (tipos, conexiones, unidades, lotes, sublotes y cultivos) vienen del backend (`ObtenerOpcionesAsync`). En modo demostración siguen siendo las listas de Figma.
- **«Última lectura»** (Monitoreo) es la hora de la lectura más reciente de los sensores visibles. El panel «Estado del broker» se actualiza con el refresco en vivo. La «Red» se deduce del servidor: IP privada, `localhost` o `.local` → «Local (sin internet)»; si no, «Internet», o «Internet (TLS)» en 8883/8884.
- **En vivo:** la página vuelve a pedir los sensores y las alertas cada 5 s, salvo en pausa o con un formulario o el detalle abierto. El refresco se detiene al salir de la página.
- **Estado de cada sensor:** está conectado si llegó una lectura dentro del tiempo de vida (TTL) de su tipo. Si no, se ve como «Desconectado» con el texto «Visto hace … (TTL … min)».
- **Contraseña del broker:** solo se envía si se escribió una nueva. El backend la guarda cifrada y nunca la devuelve.
- **El aprendiz** no tiene el permiso `sensores.tipos`, así que ve los tipos de sus propios sensores.
- **Avisos globales** (los recuadros sin cultivo elegido): se calculan con los sensores que están fuera de rango. Antes eran el texto fijo de Figma.
- **Pendientes:**
  - SE1: la imagen del tipo de sensor no se guarda en el backend (no hay columna) y solo dura mientras la app está abierta.
  - SE2: al editar un sensor, quitarle el cultivo, el lote o el sublote no se envía, porque los valores nulos no viajan en el PATCH.

## 2. Backend: puente MQTT (`src/iot/monitoreo/application/puente-mqtt.service.ts`)

- **Conexión:** al arrancar, y cada minuto, lee las conexiones activas con protocolo MQTT y los sensores MQTT activos. Se conecta a `mqtts://broker:8883` (con 8883/8884 usa TLS) con el usuario y la contraseña descifrada.
- **Suscripción:** escucha `<prefijo>/#` y la carpeta del tópico de cada sensor (`agrosoft/estacion1/#`).
- **Mensajes:**
  - Un número es la lectura del sensor de ese tópico.
  - Un JSON en `<tema>/datos`, como el que publica la estación, da una lectura por cada clave numérica. Cada lectura va al sensor con tópico `<tema>/<clave>` (o `<tema>/datos/<clave>`).
  - Los valores `null` y los textos se ignoran.
- **Cuántas lecturas guarda:** como máximo una por sensor cada `IOT_MQTT_INTERVALO_SEG` (60 s por defecto). Si cambia la condición (Normal, Exceso o Déficit), guarda de inmediato para que la alerta no espere.
- **Qué hace al guardar:** usa `registrarLectura` (último valor, alerta y aviso a administradores y al encargado), con la hora de llegada al servidor.
- **Para apagarlo:** `IOT_MQTT_DESACTIVADO=1`.
- **Base de datos:** no cambia. Solo se agregó la dependencia npm `mqtt`.
- **Estado y escucha:** el puente cuenta los mensajes del último minuto, guarda el último mensaje de cada tópico (máx. 300) y marca como «escuchando» a los sensores con mensajes en los últimos 2 minutos. «Escuchar» devuelve un mensaje de los últimos 30 s o espera el siguiente (máx. 12 s por consulta); para un tópico fuera de lo suscrito, se suscribe a su carpeta solo mientras espera.
- **Pruebas:** `puente-mqtt.service.spec.ts`, con 13 pruebas.

## 3. Firmware (`tools/firmware/AgroSoftEstacion/AgroSoftEstacion.ino`)

- Publica en `<tema>/datos` cada 10 s, en unidades reales:
  - `temperatura` en °C;
  - `humedad` en %;
  - `suelo` en %;
  - `gas` en % de la escala;
  - `uv` como índice;
  - `luz` en lux.
- También publica los valores crudos (`*_adc`) para calibrar.
- **Calibración de la humedad del suelo:** con la sonda seca y luego dentro de agua, lee `suelo_adc` en el monitor serie y ajusta `SUELO_SECO` y `SUELO_MOJADO`.
- **Credenciales:** EMQX Cloud Serverless exige usuario y contraseña. Se escriben en el portal de la placa (red `AgroSoft-Config`).
- **Varias redes WiFi (2026-12-04):** la placa recuerda hasta 5 redes y, al encender o al perder la conexión, se conecta
  sola a la de mejor señal que esté al alcance (`WiFiMulti`). Cada red se escribe **una sola vez** en el portal; el
  portal solo se abre solo si no hay ninguna red conocida cerca, o con el botón D2 (3 s). Con 5 redes guardadas, una
  nueva reemplaza la usada hace más tiempo. La red que tenía guardada el firmware anterior pasa sola a la lista.
  Monitor Serie: `redes` lista las redes (sin claves) y `olvidar <número>` borra una.

## Puesta en marcha (en este orden)

1. **En EMQX Cloud** (Access Control → Authentication), crea dos usuarios: uno para la placa y otro para el backend (por ejemplo `estacion1` y `agrosoft-backend`).
2. **En la placa:** carga el firmware, mantén el botón 3 s y en el portal escribe el usuario y la clave de `estacion1`. Deja el tema `agrosoft/estacion1`.
3. **En Agrosoft (administrador) → Sensores → Conexión:**
   - Nombre: `EMQX`.
   - Protocolo: MQTT.
   - Servidor: `k85cff4f.aka.eu-central-1.emqxsl.com`.
   - Puerto: `8883`.
   - Prefijo: `agrosoft/estacion1/`.
   - Usuario y contraseña de `agrosoft-backend`.
   - Activa: Sí. Guarda.
4. **Sensores → Tipos:** crea Temperatura (°C), Humedad relativa (%), Humedad del suelo (%), Gas (%), Radiación UV (índice) y Luminosidad (lux).
5. **Registrar sensor:** registra uno por medición, con la conexión `EMQX`, el lote y el cultivo donde está la estación, y su rango óptimo. Los tópicos son:
   - `agrosoft/estacion1/temperatura`
   - `agrosoft/estacion1/humedad`
   - `agrosoft/estacion1/suelo`
   - `agrosoft/estacion1/gas`
   - `agrosoft/estacion1/uv`
   - `agrosoft/estacion1/luz`
6. **Espera hasta un minuto:** el puente relee la configuración y se conecta. En la consola del backend debe aparecer `[PuenteMqtt] Conectado a mqtts://…` y `Escuchando agrosoft/estacion1/#`. Las tarjetas pasan a «Hace … s».
