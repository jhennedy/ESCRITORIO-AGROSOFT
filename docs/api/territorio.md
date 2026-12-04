# Contrato API: Territorio (unidades productivas, lotes, sublotes y cultivos)

Servicio del escritorio: `ITerritorioService` → `DemoTerritorioService` (simulado) / **`ApiTerritorioService`** (API).
Backend inspeccionado: `C:\BACKEND-HEXAGONAL\Agrosoft_Backend` (`src/territorio/*` y `src/produccion/cultivo`).
**No se modificó el backend ni el esquema.**

## Endpoints usados

| Operación del escritorio | Método y ruta | Permiso en el backend |
|---|---|---|
| Listar unidades / detalle de unidad | `GET /unidades-productivas` | `territorio.ver` |
| Crear unidad | `POST /unidades-productivas` | `territorio.crear` |
| Editar unidad / activar-desactivar | `PATCH /unidades-productivas/:id` | `territorio.editar` |
| Eliminar unidad | `DELETE /unidades-productivas/:id` | Solo administrador (`AdminGuard`) |
| Lotes de una unidad | `GET /lotes` (filtrado por `unidad_productiva_id` en el escritorio) | `territorio.ver` |
| Crear / editar lote | `POST /lotes`, `PATCH /lotes/:id` | `territorio.crear` / `territorio.editar` |
| Eliminar lote | `DELETE /lotes/:id` | Solo administrador |
| Sublotes de una unidad | `GET /sublotes` (filtrado por los lotes de la unidad) | `territorio.ver` |
| Crear / editar sublote | `POST /sublotes`, `PATCH /sublotes/:id` | `territorio.crear` / `territorio.editar` |
| Eliminar sublote | `DELETE /sublotes/:id` | Solo administrador |
| Cultivos de una unidad | `GET /cultivos` (filtrado por los lotes de la unidad) | `territorio.ver` |
| Crear / editar cultivo | `POST /cultivos`, `PATCH /cultivos/:id` (el backend guarda historial) | `territorio.crear` / `territorio.editar` |
| Eliminar cultivo | `DELETE /cultivos/:id` | Solo administrador |
| Nombres de responsables y encargados | `GET /usuarios` | Solo JWT |

No se usan (existen, pero ninguna pantalla los necesita todavía): `GET /:id` de cada recurso, `GET|POST /cultivo-historial`.

## Formato de los datos

| Recurso | Convención JSON | Detalles |
|---|---|---|
| Unidad | snake_case: `responsable_id`, `created_at` | `estado` ∈ `activa`, `inactiva`, `en_seguimiento`, `en_riesgo` (validado con `@IsIn`) |
| Lote | `nombre`, `unidad_productiva_id`, `coordenadas`, `descripcion`, `estado` | Respuesta con `geom` (GeoJSON Polygon), `centroide` (GeoJSON Point), `areaM2`/`areaHa` (`numeric`: llegan como texto) |
| Sublote | `nombre`, `lote_id`, `coordenadas`, `descripcion` (**obligatoria**, puede ir vacía), `estado` | Igual que lote |
| Cultivo | camelCase: `nombreCultivo`, `tipoCultivo`, `loteId`, `subloteId`, `encargadoId`, `fechaSiembra`, `fechaFinalizacion`, `costoTotal`, `estado`, `imgCultivo` | Fechas `date` → `"yyyy-MM-dd"`. Estado por defecto `activo` |

- **Coordenadas**: el escritorio envía `[{ "lat": …, "lng": … }]` (mínimo 3, sin cerrar el anillo). El backend construye el
  GeoJSON `[lng, lat]`, lo cierra y PostGIS calcula `areaM2`, `areaHa` y el centroide (`ST_Area(geography)`, `ST_Centroid`).
  El escritorio muestra el área que devuelve el servidor, no la que calcula localmente para la vista previa.
- **Estados de lote, sublote y cultivo**: en el backend son texto libre. El escritorio usa `activo` / `inactivo` para lotes y
  sublotes, y `activo`, `en_desarrollo`, `finalizado`, `cancelado` para cultivos (mismo estilo que la unidad). Al leer acepta
  también variantes (`inactiva`, `cancelada`, `en desarrollo`…).
- **Totales de la tarjeta de unidad** (lotes, sublotes, cultivos activos, área): el backend no los expone; se calculan en el
  escritorio a partir de `GET /lotes`, `GET /sublotes` y `GET /cultivos`. «Cultivos activos» = estado `activo` o `en_desarrollo`.
- **Nombre del responsable**: el backend solo devuelve `responsable_id`; el nombre sale de `GET /usuarios`. Si el rol no puede
  consultar usuarios (403), las unidades se muestran igualmente, sin nombre.
- **Identificadores**: enteros. Un id del modo simulado (`lot-1`) se rechaza antes de llamar a la API con un mensaje claro.

## Eliminación

El backend (`EliminacionTerritorioService`) no elimina un registro con dependencias y responde **409** con un mensaje en español,
por ejemplo: «El lote no se puede eliminar porque tiene 1 sublotes, 2 cultivos. Elimina o mueve primero esos registros.».
El diálogo de eliminación muestra ese mensaje tal cual. Un 403 (no administrador) se muestra como «No tienes permiso…».
La eliminación es lógica (`deleted_at`); al eliminar una unidad el backend borra también sus metas de producción.

## Limitaciones conocidas (sin cambiar el backend)

| # | Limitación | Efecto en el escritorio |
|---|---|---|
| T1 | `imgCultivo` es un texto; el escritorio guarda la foto como archivo local | La foto no se envía al servidor. Solo se muestra una imagen del servidor si es una URL `http(s)` |
| T2 | El cliente HTTP no envía campos nulos (por `forbidNonWhitelisted` y el estilo de los DTO) | En un PATCH no se puede **quitar** el sublote, el encargado o el responsable (dejarlos vacíos conserva el valor anterior) |
| T3 | `GET /lotes`, `/sublotes`, `/cultivos` no filtran por unidad | Se descargan todos y se filtran en el escritorio (válido para el volumen de una granja escuela) |
| T4 | No hay endpoint de resumen por unidad | Totales calculados en el escritorio (ver arriba) |

## Pruebas

- Automáticas: `tests/Agrosoft.Infrastructure.Tests/Territory/ApiTerritorioServiceTests.cs` (27 casos con respuestas que
  reproducen el formato real de TypeORM: `numeric` como texto, GeoJSON, `date`).
- En vivo contra PostgreSQL: **pendiente**. La tabla `usuarios` de `Agrosoftbd` está vacía (el administrador inicial no se creó),
  por lo que no se puede obtener un JWT. Ver la sección «Verificación en vivo» del README.


## Verificación en vivo (2026-12-02, administrador, `Agrosoftbd`)

Hecha desde el escritorio en modo API y comprobada con `SELECT` (solo lectura):

| Paso | Resultado en PostgreSQL |
|---|---|
| Lista inicial | Vacía, igual que la base (las filas anteriores tenían `deleted_at`) |
| Crear unidad «Prueba Desktop UP» con responsable id 2 | `unidades_productivas` id 2, `responsable_id` 2, `activa` |
| Crear lote con 4 vértices | `lotes` id 2, `POLYGON((-75.28 2.93,…))` en orden [lng, lat], `areaM2` 6638.44 calculado por PostGIS (igual al del escritorio), centroide correcto |
| Crear sublote dentro del lote | `sublotes` id 1, `lote_id` 2, `areaM2` 1475.21 |
| Crear cultivo «Fríjol Desktop» en lote y sublote | `cultivos` id 2, `tipo_cultivo` Leguminosas, `encargado_id` 2, `fecha_siembra` 2026-12-02 |
| Editar unidad (nombre, descripción, responsable 2→1) | Actualizada; la lista del escritorio la muestra al volver a consultar |
| Editar lote (nombre, descripción, estado → inactivo) | Actualizado |
| Eliminar lote con sublote y cultivo | El backend responde 409; el escritorio muestra «El lote no se puede eliminar porque tiene 1 sublotes, 1 cultivos…» y no se borra nada |
| Eliminar cultivo | `deleted_at` con fecha (borrado lógico) |

| Eliminar sublote, lote y unidad (ya sin dependencias) | `deleted_at` con fecha en los tres; el escritorio muestra «No se encontraron unidades productivas» |

### Roles (2026-12-02, usuarios de prueba creados desde el escritorio)

| Rol | Resultado |
|---|---|
| Encargado técnico | Ve Territorio; crea la unidad «UP Técnico» (`unidades_productivas` id 3, `responsable_id` 3); ve «Editar unidad» y «Agregar lote»; **no** ve «Eliminar» ni «Desactivar» |
| Aprendiz | Ve la unidad y sus lotes en solo lectura: sin «Nueva unidad productiva», «Editar», «Agregar lote» ni «Eliminar» |
| Administrador | Todas las acciones (tabla anterior) |

La unidad «UP Técnico» (id 3) se dejó como dato de prueba para la etapa de Actividades.

Incidencia: justo después de eliminar el cultivo la ventana se cerró por un desbordamiento de pila dentro del
motor de dibujo de WPF (`wpfgfx_cor3.dll`, código `0xc00000fd`). No se pudo repetir en modo simulado con el mismo
caso (borrar el único cultivo de una unidad) ni con otros borrados. No volvió a ocurrir en más de una hora de pruebas
posteriores (Territorio, Usuarios e Inventario, tres ventanas en modo API). Sigue en observación.
