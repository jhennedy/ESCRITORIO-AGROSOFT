# Inventario: contrato con la API NestJS

Etapa 4.2. Servicios del escritorio:

| Servicio | Real (modo API) | Simulado |
|---|---|---|
| `IInventarioService` | `ApiInventarioService` | `DemoInventarioService` |
| `IReservasInventarioService` (reservas y catálogos) | `ApiReservasInventarioService` | `DemoReservasInventarioService` |
| `IMovimientosInventarioService` (nuevo) | `ApiMovimientosInventarioService` | `DemoMovimientosInventarioService` |

Contrato leído del backend (`Agrosoft_Backend`, commit `58359a1`): controladores, DTO y entidades ORM de
`inventario/insumos`, `inventario/almacenes`, `inventario/movimientos_isumos`, `catalogos/categorias`,
`catalogos/proveedores` y `actividades_detalles/*`. No se modificó el backend.

## Endpoints usados

| Método y ruta | Permiso | Uso en el escritorio |
|---|---|---|
| `GET /insumos`, `GET /insumos/:id` | `inventario.ver` | Tabla de ítems, detalle, formulario de edición |
| `POST /insumos` | `inventario.crear` | Registrar insumo o herramienta |
| `PUT /insumos/:id` | `inventario.editar` | Editar, dar de baja, guardar mantenimiento |
| `DELETE /insumos/:id` | `inventario.eliminar` (solo administrador) | Eliminar ítem (borrado lógico) |
| `GET/POST /categorias`, `PATCH/DELETE /categorias/:id` | ver / crear / editar / eliminar | Catálogos › Categorías |
| `GET/POST /proveedores`, `PATCH/DELETE /proveedores/:id` | ídem | Catálogos › Proveedores |
| `GET/POST /almacenes`, `PUT/DELETE /almacenes/:id` | ídem | Catálogos › Almacenes |
| `POST /movimientos-insumos` | `inventario.crear` | Pestaña Movimientos |
| `GET /movimientos-insumos/insumo/:insumoId` | `inventario.ver` | Kárdex del detalle de insumo |
| `GET /actividades`, `GET /actividades/:id/insumos-reserva`, `/herramientas`, `/responsables` | `actividades.ver` | Pestaña Reservas y reservas del detalle (solo lectura) |

Permisos sembrados en `rol_permisos` (verificado en `Agrosoftbd` el 2026-12-02): el administrador tiene
`inventario.{ver,crear,editar,eliminar}`; el encargado técnico `ver,crear,editar`; el aprendiz solo `ver`. Coincide con
`PermissionService` del escritorio. Los tres roles tienen `actividades.ver`.

## Formato y conversión

- Las propiedades llegan en camelCase (`presentacionTipo`, `stockReservado`…); las columnas `numeric` llegan como texto
  (`"50.00"`) y se leen como número (`AllowReadingFromString`).
- **Categoría, proveedor y almacén** se guardan por id y son **obligatorios** en la API. El escritorio los muestra y elige
  por nombre y los traduce con los catálogos del servidor (`CatalogosApi`). Si el nombre no existe, no se envía nada y se
  muestra: «"X" no está registrado en el servidor. Regístralo primero en Inventario › Catálogos › …».
- **Tipo**: `HERRAMIENTA` ↔ herramienta, `MAQUINARIA` ↔ activo; el resto son insumos. Al guardar un insumo el tipo del
  backend se deduce de la categoría (fertiliz/abono → `FERTILIZANTE`, herbicid → `HERBICIDA`, semilla → `SEMILLA`,
  pestic/insectic/fungic/agroqu → `PESTICIDA`, otro → `OTRO`).
- **Estado**: `INACTIVO` ↔ Inactivo, `DADO_DE_BAJA` ↔ De baja, `MANTENIMIENTO` ↔ Mantenimiento, `AGOTADO` ↔ Agotado.
  `ACTIVO` se muestra como Disponible, Bajo stock o Agotado según disponible (stock de uso − reservado) y mínimo. Al
  guardar, esos tres estados deducidos se envían como `ACTIVO` (el backend nunca fija `AGOTADO` por sí solo). Si el ítem
  estaba en mantenimiento y el formulario lo deja «Activo», se conserva `MANTENIMIENTO`.
- `stockUso`, `precioUnitarioUso`, `costoUnitario` y `valorInventario` los calcula el backend (`calcularDerivados`).
  `stockReservado` **nunca** se envía: lo administran las actividades.
- Fechas `date` (`fechaAdquisicion`, `fechaUltimoMantenimiento`, `fechaBaja`) como `"yyyy-MM-dd"`.

## Movimientos

`POST /movimientos-insumos` con `insumoId`, `tipo` (`ENTRADA | SALIDA | AJUSTE | TRASLADO`), `cantidadPresentacion`,
`costoUnitarioPresentacion` (solo en entradas), `descripcion`, `almacenOrigenId`, `almacenDestinoId`. El usuario lo toma
el backend del JWT. Efecto en el stock (lo hace el backend en la misma transacción):

- Entrada suma; Salida resta y responde 400 si supera lo disponible (stock − reservado); **Ajuste fija el stock
  contado** (la cantidad es el total, no la diferencia); Traslado exige almacén destino y cambia el almacén del insumo.
- Tras registrar, el escritorio vuelve a leer los ítems para mostrar el stock nuevo.

## Reservas

En el backend las reservas que descuentan el disponible son las de **cada actividad**: `POST /actividades` crea las filas
de `actividades_insumos_reserva` y suma `insumos.stockReservado`; completar la actividad descuenta lo usado y libera la
reserva. El recurso independiente `/reservas` **no** toca el stock, por eso no se usa.

Por lo tanto, en Inventario las reservas son de solo lectura: actividades no completadas ni canceladas, con sus insumos
reservados, herramientas asignadas y responsables. `ReservarAsync`, `LiberarActividadAsync` y
`CambiarEstadoActividadAsync` no envían nada en modo API; reservar y liberar ocurrirá al conectar Actividades (etapa 4.3).

## Diferencias con el modo simulado (documentadas, no ocultas)

| # | Situación | Comportamiento con datos reales |
|---|---|---|
| I1 | El prototipo registra un egreso en Finanzas al comprar o registrar una entrada | No se registra: Finanzas aún es simulado y no se mezclan datos de demostración con datos reales. Se activará al conectar Finanzas |
| I2 | Formulario: listas fijas del prototipo (categorías, proveedores con «Sin asignar», almacenes) | Salen de los catálogos del servidor; no hay «Sin asignar» porque el proveedor es obligatorio |
| I3 | Movimientos: actividades y unidad destino de ejemplo | Solo «Sin actividad»; la unidad destino no se muestra (la API no la guarda) |
| I4 | Detalle de insumo: kárdex y reservas de ejemplo | Kárdex real del insumo y reservas reales de sus actividades |
| I5 | Detalle de herramienta: usos de ejemplo | Vacío: el backend no registra horas reales de uso por actividad. «Guardar mantenimiento» guarda `fechaUltimoMantenimiento` |
| I6 | Depreciar por horas | No existe en el backend: se deduce de `vidaUtilHoras > 0` |
| I7 | Pestaña Reservas sin permiso `actividades.ver` | Inventario se carga igual y la pestaña queda vacía |
| I8 | Formulario: «Proveedor (opcional)» | «Proveedor» obligatorio (la API lo exige) |
| I9 | Catálogos: ubicación del almacén opcional | Obligatoria: «Agregar» no se habilita sin ella; si el servidor la rechaza igual, se muestra «La ubicación del almacén es obligatoria» y la lista no cambia |
| I10 | Nota del formulario «…y el egreso de la compra en Finanzas» | «Al guardar se registra el ingreso en el inventario.» (ver I1) |

## Observaciones del backend (sin cambios; se informan)

- `GET /actividades/:id/insumos-reserva` y `/herramientas` ignoran el id y devuelven **todas** las filas. El escritorio
  filtra por `actividadId`. Conviene corregirlo en el backend.
- `/reservas` existe pero no afecta `stockReservado`, lo que puede confundir a otros clientes.
- Para herramientas (`HERRAMIENTA`) el backend guarda `costo_unitario` y `valor_inventario` en 0 aunque haya
  `costo_adquisicion`. El escritorio calcula el costo por unidad (`costoAdquisicion / stockPresentacion`) para mostrarlo.
- Una entrada con otro costo no cambia `precio_unitario_presentacion` (no hay costo promedio): el valor del inventario
  sigue usando el precio registrado al crear el insumo.

## Pruebas

- `tests/Agrosoft.Infrastructure.Tests/Inventory/ApiInventarioServicesTests.cs` (31 casos): JSON con la forma real de
  TypeORM, traducción de ids, tipos y estados, POST/PUT/DELETE, sincronización de catálogos, errores 400/409, reservas
  filtradas por actividad, movimientos y kárdex.
- `tests/Agrosoft.Desktop.Tests/Modules/Inventory/InventarioDatosRealesTests.cs` (11 casos): ViewModels en modo API, textos
  según el origen de los datos y ubicación obligatoria del almacén.
- `IntegracionApiTests`: la etiqueta «Datos de demostración» no cuenta los parámetros `[SoloEnModoSimulado]`.
- `ModoDatosTests`: en modo API se usan los tres servicios reales.

## Verificación en vivo (2026-12-02, `Agrosoftbd`)

Desde el escritorio en modo API, comprobado con `SELECT` de solo lectura tras cada paso:

| Paso | Resultado en PostgreSQL |
|---|---|
| Lista inicial | Vacía, igual que `insumos` (0 filas) |
| Catálogos: crear «Fertilizante» (Insumo) y «Herramienta manual» (Herramienta) | `categorias` id 1 y 2 con su `tipo` |
| Catálogos: crear proveedor, editarlo y eliminarlo | `proveedores` id 2 actualizado por PATCH (mismo id) y luego `deleted_at` con fecha |
| Catálogos: almacén sin ubicación | Mensaje «La ubicación del almacén es obligatoria»; no se envía nada (0 filas) |
| Catálogos: crear «Bodega principal» y «Bodega de herramientas» | `almacenes` id 1 y 2 con ubicación y descripción |
| Registrar insumo (6 bultos de 50 kg a $42.000) | `insumos` id 1: `stock_uso` 300000, `precio_unitario_uso` 0.84, `valor_inventario` 252000, `tipo_insumo` FERTILIZANTE (deducido de la categoría), `creado_por_usuario_id` 1 |
| Registrar herramienta (10 und, $350.000) | `insumos` id 2: `tipo_insumo` HERRAMIENTA, `costo_adquisicion` 350000, almacén 2 |
| Entrada de 4 bultos | `movimientos_insumos` id 1 ENTRADA; stock 6 → 10 |
| Salida de 20 bultos (más que lo disponible) | 400 del backend; el escritorio muestra «No hay stock disponible suficiente para esta salida»; no se guarda nada |
| Ajuste por conteo a 10 | AJUSTE; el stock queda en exactamente 10 |
| Salida de 2 bultos | SALIDA con origen almacén 1; stock 10 → 8 |
| Traslado de 8 bultos al almacén 2 | TRASLADO 1 → 2; `insumos.almacen_id` = 2, stock sin cambio |
| Kárdex del detalle | Muestra los movimientos de `movimientos_insumos` del insumo, del más reciente al más antiguo |
| Editar insumo (nombre, descripción, mínimo) | PUT: cambian esos campos; stock y almacén se conservan; no se crea movimiento |
| Técnico registra un insumo | `insumos` id 3, `creado_por_usuario_id` 3 |
| Administrador lo elimina | `deleted_at` con fecha (borrado lógico); desaparece de la lista |

Roles:

| Rol | Resultado |
|---|---|
| Administrador | Todo: registrar, editar, eliminar, movimientos y catálogos completos |
| Encargado técnico | Registra y edita ítems, registra movimientos (`usuarioId` 3 en el movimiento 8), agrega y edita en Catálogos; **no** ve «Eliminar» ni la papelera de Catálogos |
| Aprendiz | Solo consulta: sin «Registrar», «Editar», «Eliminar», sin formularios en Catálogos y sin «Guardar movimiento» |

### Fallo encontrado y corregido durante la prueba

Las tarjetas Entrada/Salida/Ajuste/Traslado son `RadioButton` que eligen con su `Command` y muestran el estado marcado
con un enlace de un solo sentido. Al marcarlas sin clic (automatización de la interfaz o lector de pantalla, con
`SelectionItemPattern.Select`) la tarjeta se veía elegida, pero el ViewModel seguía en «Entrada». Así se registraron dos
entradas por error (movimientos 2 y 4, de 20 y 2 bultos), que se compensaron con ajustes por conteo (movimientos 3 y 5).
El kárdex conserva las cuatro filas porque los movimientos no se borran.

Corrección: `SeleccionAssist.EjecutarAlMarcar` (`Shared/Controls`) ejecuta el `Command` también cuando la opción se
marca sin clic. Se aplicó a los tipos de movimiento, los tipos de reporte y el periodo del sensor (comandos que solo
asignan un valor; las pestañas que navegan no lo usan). Comprobado en vivo: la salida elegida por automatización se
guardó como SALIDA (movimiento 8). Pruebas: `SeleccionAssistTests`.

También se corrigió la etiqueta «Datos de demostración»: aparecía en Inventario porque la página recibe
`IFinanzasService` (todavía simulado), que solo usa en modo simulado. Ese parámetro se marca con
`[SoloEnModoSimulado]` y el Shell lo ignora.

Datos de prueba que quedan en la base: categorías 1–2, proveedor 1, almacenes 1–2, insumos 1–2 (el 3 eliminado) y
los movimientos 1–8.
