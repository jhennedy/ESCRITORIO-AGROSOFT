# Dashboard: de dónde salen los datos

Conectado el 2026-12-04. El backend no tiene un endpoint de resumen. `ApiDashboardService` arma el Dashboard, como Reportes, con los servicios que ya están conectados. **No hay endpoints nuevos ni cambios en la base de datos.**

## Administrador: panel de sensores

| Bloque | Origen |
|---|---|
| Temperatura, Humedad aire, Humedad suelo y Luz | Último valor del sensor **conectado** de ese tipo con la lectura más reciente (`GET /sensores`). Muestra «--» si no hay ninguno. |
| Lecturas en tiempo real (en Figma era un recuadro vacío) | Botones para elegir la variable y una gráfica de línea con la franja verde del rango óptimo (umbral). Dibuja las últimas 30 lecturas guardadas (el backend guarda una por minuto) más el valor actual, que avanza en cada refresco de 10 s; los puntos fuera de rango salen en rojo. Debajo: valor actual, mínimo y máximo de 24 h, rango óptimo y lecturas fuera de umbral. Origen: `GET /sensores/:id/lecturas?horas=24`, reutilizado durante 60 s. |
| Estado de conexión de sensores | En línea = activo y conectado. Desconectado = activo sin lectura dentro de su TTL. Inactivo = desactivado. |
| Alertas por lote y tipo | `GET /sensor-alertas` de los **últimos 7 días**, agrupadas por lote: Exceso = «Sobre máximo» y Déficit = «Bajo mínimo». |
| Registro de mediciones | Último valor de cada sensor activo (máximo 12), primero los que están fuera de rango. Si sale del rango más de un 25 % del ancho del rango es «Crítico»; si sale menos, «Advertencia». |
| Barra superior («En línea · 12 de 12 sensores · hora») | Se calcula con el mismo resumen. Antes era el texto fijo «Conectando... / Sin lecturas aún». |

El panel se refresca cada 10 s mientras está abierto.

## Encargado técnico

| Indicador | Origen |
|---|---|
| Mis unidades | Unidades de las que es responsable (por id o por nombre). |
| Actividades | Actividades de sus unidades que no están completadas. |
| Incidencias | Contingencias de sus unidades que siguen abiertas (Activa o En seguimiento). |
| Cosechas recientes | Las 4 cosechas más recientes de sus unidades. |

## Aprendiz

| Indicador | Origen |
|---|---|
| Mis tareas pendientes | Tareas del calendario a su nombre que no están completadas. |
| Mis unidades | Unidades donde tiene tareas, actividades o incidencias a su nombre. |
| Incidencias registradas | Contingencias a su nombre. |
| Mis tareas de hoy | Sus tareas sin completar desde hoy en adelante (máximo 5). |
| Alertas de sensores | Sensores fuera de rango (Crítico o Advertencia) o sin conexión. |

## Permisos y errores

- Si el rol no tiene permiso para una parte, esa parte queda vacía y el resto del Dashboard se muestra igual. Por ejemplo, un aprendiz sin `sensores.ver` no ve alertas.
- Si el servidor no responde, se muestra el mensaje de error de siempre.

**Pendiente DB1:** «Mis …» compara el nombre completo del usuario con el texto «Responsable» de tareas, actividades e incidencias, porque esos registros no traen el id del responsable. Dos personas con el mismo nombre se confundirían.
