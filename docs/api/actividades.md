# Contrato API: Actividades y Calendario

Servicios del escritorio:
- `IActividadesService`: `DemoActividadesService` en modo simulado, **`ApiActividadesService`** en modo API.
- `ITareasService` (Calendario): `DemoTareasService` en modo simulado, **`ApiTareasService`** en modo API.

Backend inspeccionado en solo lectura: `Agrosoft_Backend/src/produccion/actividad` y `src/actividades_detalles/*`.
**No se modificó el backend ni el esquema.**

## Regla de diseño

En modo API la pantalla es **idéntica al prototipo de Figma**: mismas pestañas, modales, botones, avisos, calendario
(empieza en agosto de 2026) y accesos por rol. Solo cambian los datos, que vienen del servidor:
- Las listas del formulario (lotes, sublotes, cultivos, personal) y el inventario reservable.
- Costos, estado, historial y evidencias.

Lo que el backend todavía no puede guardar se conserva en memoria mientras la aplicación está abierta (ver «Pendientes
del backend»).

## Acceso por rol (como el prototipo)

| Rol | Menú «Actividades» | Registrar y editar | Cambiar estado (y completar) |
|---|---|---|---|
| Administrador | Sí, con un cultivo activo | Sí | Sí |
| Encargado técnico | Sí, con un cultivo activo; también desde su Dashboard | Sí | No |
| Aprendiz | Sí, con un cultivo activo | No, solo lectura | No |

En el backend: el técnico tiene `actividades.crear/editar/ver` y el aprendiz solo `actividades.ver`.

## Endpoints usados

| Operación del escritorio | Método y ruta | Permiso |
|---|---|---|
| Lista, calendario y tareas | `GET /actividades` | `actividades.ver` |
| Detalle (responsables, reservas, usos, servicios, historial, costos) | `GET /actividades/:id` | `actividades.ver` |
| Evidencias | `GET /actividades/:id/evidencias` | `actividades.ver` |
| Registrar (con reservas, herramientas y responsables) | `POST /actividades` | `actividades.crear` |
| Editar datos, horas y tarifa, estado pendiente o en progreso | `PATCH /actividades/:id` (con `motivo`, queda en el historial) | `actividades.editar` |
| Completar (descuenta lo usado, libera la reserva y suma los costos al cultivo) | `POST /actividades/:id/completar` | `actividades.editar` |
| Agregar servicio | `POST /actividades/:id/servicios` | `actividades.editar` |
| Cargar fotografía (base64, JPG, PNG o WEBP, máximo 450 KB) | `POST /actividades/:id/evidencias` | `actividades.editar` |
| Listas del formulario | `GET /cultivos`, `/lotes`, `/sublotes`, `/usuarios`, `/insumos`, catálogos | — |

## Verificación en vivo (2026-12-02, administrador, `Agrosoftbd`)

| Paso | Resultado en PostgreSQL |
|---|---|
| Registrar «Fertilización de fondo» con reserva de 5.000 g, herramienta y responsable | `actividades` id 1 `pendiente`; reserva creada y `insumos.stock_reservado` de 0 a 5000; herramienta en `actividades_herramientas`; responsable con 4 h × 9.000; `cultivos.costo_total` sube a 36.000 |
| Cambiar a «En progreso» con motivo | `estado = en_progreso`; fila en `actividad_historial` |
| Anotar uso real de 4.000 g y completar con motivo | `estado = completada`; `stock_uso` de 350.000 a 346.000; `stock_reservado` vuelve a 0; `movimientos_insumos` id 9 `SALIDA` 4.000 ($3.360); fila en `actividades_insumos_uso`; fila en `usos_herramientas`; `cultivos.costo_total` sube a 39.360; segunda fila en el historial |

Esta prueba se hizo con la primera versión de la conexión, cuya única diferencia eran textos y avisos visibles. La
versión actual, que deja la pantalla igual a Figma, está cubierta por las pruebas automáticas. La prueba en vivo con los
tres roles quedó pendiente porque el usuario decidió omitirla el 2026-12-02.

## Pendientes del backend

Estos puntos necesitan autorización para modificar el backend. Mientras tanto, la pantalla se comporta como Figma y el
dato solo se guarda en memoria.

| # | Funcionalidad de Figma | Por qué no se guarda | Cambio necesario |
|---|---|---|---|
| AC1 | «Agregar reserva» de insumo después de registrar | `POST /actividades/:id/insumos-reserva` no valida el disponible ni suma `stockReservado`, y `completar` rechaza el uso de un insumo sin esa reserva | Que el endpoint valide el disponible y reserve como `POST /actividades` |
| AC2 | «Agregar reserva» de herramienta después de registrar | La fila de Figma llega con 0 horas y el backend exige al menos 0,01; además guarda una sola unidad por herramienta | Aceptar 0 horas estimadas y unidades |
| AC3 | Proveedor del servicio | `actividades_servicios` no tiene esa columna | Agregar la columna `proveedor` (cambia el esquema) |
| AC4 | «Guardar uso real» antes de completar | No existe dónde guardar el uso previsto; se envía al completar | Campo o endpoint para el uso previsto |
| ~~AC5~~ | Calendario: crear, editar y eliminar tareas, y prioridad | **Resuelto el 2026-12-03** (ver «Calendario (AC5)») | — |

## Calendario (AC5)

Cambio en el backend autorizado por el usuario el 2026-12-03. Solo agrega cosas: la web sigue igual. El esquema se
respaldó antes en `C:\AGROSOFT-RESPALDOS\Agrosoftbd-antes-AC5-PR1-20261203-1442.dump`.

| Qué | Backend | Escritorio (`ApiTareasService`) |
|---|---|---|
| Tareas de actividades | Columna nueva `actividades.prioridad` (`baja`/`media`/`alta`, vacía = media) en `POST`/`PATCH /actividades` | Título, descripción, fecha y hora, prioridad, responsable principal y pendiente ↔ en progreso: `PATCH /actividades/:id` con solo lo que cambió. «Completada»: `POST /actividades/:id/completar` (descuenta el inventario). «Vencida» se calcula con la fecha y no se envía |
| Responsable desde el calendario | — | El elegido pasa a ser el principal con las horas y la tarifa del anterior. Debe ser un usuario activo |
| Eliminar una actividad | `DELETE /actividades/:id` (permiso nuevo `actividades.eliminar`, solo administrador). Solo si está **pendiente** y sin insumos usados, servicios ni cosechas. Libera lo reservado, descuenta la mano de obra del cultivo, deja historial y hace borrado lógico (`deleted_at`) | Si el servidor lo rechaza, se muestra su mensaje y la tarea sigue |
| Tareas creadas en el calendario | Tabla nueva `tareas_calendario` y rutas `GET`/`POST /tareas-calendario`, `PATCH`/`DELETE /tareas-calendario/:id` (permisos de actividades). No tienen cultivo ni costos; unidad y responsable son el texto elegido | Id con prefijo `tc-`. Las creadas en la sesión se muestran primero, como en el prototipo |

Al borrar una actividad, su transacción automática de mano de obra desaparece de Finanzas la próxima vez que se generan
las transacciones (`POST /transacciones-financieras/generar` ya retira las que no corresponden).

Otras limitaciones:
- **Reabrir una actividad completada:** se rechaza con un mensaje, porque el inventario usado ya se descontó.
- **Hora de los registros:** Windows está en UTC+05:30 y PostgreSQL en UTC. Las fechas que crea la base (`created_at`)
  se ven 5 h 30 min antes de la hora real. Las fechas que envía el escritorio se guardan bien. Es configuración del
  backend o de Docker.

## Pruebas

- `tests/Agrosoft.Infrastructure.Tests/Activities/ApiActividadesServiceTests.cs`: contrato, mapeos, completar, uso
  pendiente, reservas y proveedor en memoria.
- `tests/Agrosoft.Desktop.Tests/Modules/Activities/ActividadesDatosRealesTests.cs`: con datos reales la pantalla sigue
  igual a Figma (calendario, modal «Nueva reserva», avisos), pero usa las opciones, el historial y las evidencias del
  servidor.
