# Diagnóstico de integración: Agrosoft Escritorio → API NestJS → PostgreSQL

Fecha: 2026-12-02. Backend inspeccionado: `C:\BACKEND-HEXAGONAL\Agrosoft_Backend` (rama actual, último commit
`f4a9da6`). **No se modificó el backend ni el esquema de PostgreSQL.**

## 1. Arquitectura

```
Agrosoft Escritorio (WPF, .NET 10)  ──HTTP/JSON + JWT──▶  API NestJS  ──TypeORM──▶  PostgreSQL (PostGIS 16)
```

- El escritorio **no** conoce PostgreSQL: no tiene cadena de conexión ni credenciales de base de datos.
- El backend lee las credenciales de su propio `.env` (`DB_*`, `JWT_SECRET`, `CORS_ORIGIN`, `IOT_API_KEY`).
- PostgreSQL corre en Docker (`docker-compose.yml`, contenedor `agrosoft_v2`, puerto 5432).
- `synchronize: true` en TypeORM: el esquema lo genera el backend a partir de sus entidades.

## 2. Seguridad del backend (verificada en el código)

- Guards **globales** (`APP_GUARD`): `JwtAuthGuard` → `RolesGuard` → `PermisosGuard`.
  Toda ruta exige JWT salvo las marcadas con `@Public()`.
- `@Permiso("modulo.accion")` se valida **contra la base en cada petición** (`rol_permisos` + `usuario_permisos`);
  el administrador siempre pasa. `@Roles(...)` y `AdminGuard` también consultan el rol en la base.
- `ValidationPipe` con `whitelist` + `forbidNonWhitelisted`: enviar un campo no declarado devuelve 400.
- Contraseñas con bcrypt. JWT con expiración (`JWT_EXPIRES_IN`).

### Observaciones de seguridad en el backend (no corregidas: requieren autorización)

| # | Hallazgo | Riesgo |
|---|---|---|
| S1 | `POST /usuarios` solo exige JWT: no tiene `@Permiso` ni `AdminGuard`. Cualquier usuario autenticado (incluido un aprendiz) puede crear cuentas activas de Aprendiz o Encargado técnico. | Alto |
| S2 | `POST /usuarios` devuelve la entidad de dominio completa, **incluido `passwordHash`**. | Medio |

El escritorio **no confía** en ocultar botones: toda acción se envía a la API, que es quien autoriza.
Si la API responde 403, el escritorio muestra «No tienes permiso para realizar esta acción».

## 3. Estado del escritorio antes de esta etapa

| Pieza | Estado |
|---|---|
| `ApiOptions` (sección `Api`: `BaseUrl`, `TimeoutSeconds`) | ✅ Centralizada y validada al iniciar |
| `HttpClient` con nombre `AgrosoftApi` + `AuthHeaderHandler` (Bearer) | ✅ |
| `ApiAuthService` (`POST auth/login`) | ✅ Real, seleccionable con `Auth:Proveedor` |
| Token | ✅ Solo en memoria (`SessionService`), nunca en disco |
| Resto de servicios (17) | ❌ Simulados (`Demo*Service`) |
| Manejo genérico de errores HTTP / pérdida de conexión | ❌ Solo existía para el login |
| Indicador de carga / error de carga por página | ❌ |
| Identificación de datos simulados en modo API | ❌ |

## 4. Matriz módulo por módulo

Leyenda: ✅ se puede conectar con lo que existe · ⚠️ existe pero el contrato no coincide del todo con la pantalla ·
❌ no existe en el backend (necesita desarrollo en NestJS).

### Usuarios y perfiles — **conectado en esta etapa (Etapa 3)**
- Pantallas: Usuarios (tabla, crear, editar, activar/desactivar), Programas de formación, Mi Perfil.
- Servicio: `IUsuariosService` → `DemoUsuariosService` / **`ApiUsuariosService`**.
- Endpoints: `GET /usuarios` (JWT), `POST /usuarios`, `PATCH /usuarios/:id`, `DELETE /usuarios/:id` (Admin),
  `PATCH /usuarios/me/password`, `GET|POST|PATCH|DELETE /programas-formacion` (Admin),
  `GET /programas-formacion/opciones` (público), `GET /roles/opciones` (público), `GET /permisos/mios`.
- Limitaciones del backend:
  - El nombre de un programa es un **catálogo cerrado** (`ADSO`, `AGRICULTORES`). El escritorio solo puede registrar
    programas con esos nombres; cualquier otro se rechaza con un mensaje claro.
  - `POST /usuarios` no admite el rol Administrador (solo lo crea el seeder).
  - El «nivel» (Técnico/Tecnólogo/…) se guarda en el campo libre `tipo`.

### Territorio y unidades productivas — **implementado en Etapa 4.1** (verificado en vivo)
- Pantallas: Unidades, Detalle de unidad (lotes, sublotes, cultivos), formularios y editor de coordenadas.
- Servicio: `ITerritorioService` → `DemoTerritorioService` / **`ApiTerritorioService`** ([contrato](territorio.md)).
- Endpoints: `unidades-productivas`, `lotes`, `sublotes`, `cultivos` (CRUD; DELETE solo Admin), `cultivo-historial` (sin usar).
- Geometría resuelta: el escritorio envía `[{lat, lng}]` y PostGIS calcula área y centroide; la respuesta es GeoJSON `[lng, lat]`.

### Cultivos — ✅ (dentro de Territorio): `GET|POST|PATCH|DELETE /cultivos`, `GET|POST /cultivo-historial`.

### Producción / Cosechas — ⚠️
- Pantallas: Cosechas. Servicio `ICosechasService`.
- Endpoints: `lotes-produccion` (GET, POST, PATCH, DELETE), `movimientos-produccion` (GET, POST), `productos_agro` (CRUD).
- Falta: no hay un recurso «cosecha» como tal; hay que mapear cosecha ↔ lote de producción.

### Actividades / Calendario (tareas) — ✅ / ⚠️
- Pantallas: Actividades, Detalle, Formulario, Calendario, Detalle de tarea.
- Servicios: `IActividadesService`, `ITareasService`.
- Endpoints: `actividades` (GET, GET :id, POST, PATCH, `POST :id/completar`, `POST :id/servicios`) y sub-recursos
  `actividades/:id/{evidencias,herramientas,historial,insumos,insumos-reserva,insumos-uso,responsables,servicios,usos-herramientas}`.
- Falta: `DELETE /actividades/:id`; un recurso «tarea» separado (el calendario debe construirse sobre actividades).
- **Conectado (2026-12-02):** `ApiActividadesService` y `ApiTareasService`, con la pantalla idéntica a Figma.
  Pendientes AC1–AC4 en [actividades.md](actividades.md) (AC5 resuelto el 2026-12-03).

### Incidencias (Contingencias) y Tratamientos — ✅
- Pantallas: Contingencias, Tratamientos. Servicio `IFitosanitarioService`.
- Endpoints: `contingencias` (CRUD), `tratamientos-fitosanitarios` (GET, POST, PATCH, `POST :id/aprobacion`).
- Falta: `DELETE /tratamientos-fitosanitarios/:id`.

### Inventario y Reservas — ✅
- Pantallas: Inventario (insumos, herramientas, movimientos), Registrar insumo, Detalles, Reservas.
- Servicios: `IInventarioService`, `IReservasInventarioService`.
- Endpoints: `insumos`, `almacenes`, `reservas` (CRUD), `movimientos-insumos` (GET, POST, `GET insumo/:id`),
  `categorias`, `proveedores` (CRUD).
- Resuelto: herramientas y maquinaria son filas de `insumos` con `tipoInsumo` HERRAMIENTA o MAQUINARIA.
- **Conectado (etapa 4.2)**: `ApiInventarioService`, `ApiReservasInventarioService`, `ApiMovimientosInventarioService`.
  Las reservas reales son las de cada actividad (`actividades_insumos_reserva`); `/reservas` no afecta el stock y no se
  usa. Contrato y diferencias con el modo simulado en [inventario.md](inventario.md).

### Comercialización y Ventas — ✅
- Pantallas: Ventas, Nueva venta, Detalle, Factura.
- Servicio: `IVentasService`.
- Endpoints: `ventas` (GET, GET :id, POST, `POST :id/pagos`, `POST :id/anular`, `GET factura-publica/:codigo` público),
  `ventas-detalles`, `facturas`, `pagos`, `clientes`, `historial-precios-lote` (CRUD).

### Finanzas — ⚠️
- Pantallas: Finanzas, Registrar transacción, Metas. Servicio `IFinanzasService`.
- Endpoints: `transacciones-financieras` (GET, POST, `POST generar`), `metas-produccion` (GET, POST).
- Falta: editar/eliminar transacciones y metas (no hay PATCH/DELETE).

### Reportes — ❌
- Pantalla: Reportes. Servicio `IReportesService`.
- No existe ningún endpoint de reportes. Opción sin tocar el backend: calcular los reportes en el escritorio a partir
  de los GET de cada módulo (se hará al final de la Etapa 4).

### Sensores e IoT — ✅ / ⚠️
- Pantallas: Sensores, Detalle, Registro de sensor. Servicio `ISensoresService`.
- Endpoints: `sensores` (GET, GET :id, `GET :id/lecturas`, POST, PATCH, DELETE, `POST :id/lecturas`),
  `tipos-sensores` (CRUD), `sensor-alertas` (GET), `iot-global-config` (GET, POST, PATCH, `POST probar`),
  `sensor-lecturas` (POST público con `IOT_API_KEY`, solo para dispositivos), `riego/balance`.
- Falta: histórico agregado por rango (el escritorio tendrá que agregarlo desde `:id/lecturas`).

### Notificaciones — ✅
- Pantallas: campana del encabezado, Notificaciones, Configuración (preferencias).
- Servicio: `INotificacionesService` → `DemoNotificacionesService`.
- Endpoints: `GET /notificaciones`, `GET conteo`, `GET|PUT preferencias`, `PATCH leer-todas`, `PATCH :id/leida`,
  `DELETE :id`.

### Wiki — ⚠️
- Pantallas: Wiki, Formulario de artículo. Servicio `IWikiService`.
- Endpoints: `epas` (CRUD: enfermedades, plagas y arvenses), `tipos-cultivos-wiki` (GET, POST), `wiki-tipo-epa` (GET, POST).
- Falta: artículos genéricos de wiki; solo se pueden mostrar fichas EPA.
- 2026-12-03: la Wiki muestra además, de solo lectura, el catálogo público de AgroVisión (`agrovision/catalogo`). Ver [wiki.md](wiki.md).

### Dashboard — ❌
- No hay endpoint de resumen. Se calculará a partir de los GET de los módulos ya conectados.

### Registro público y recuperación de contraseña — ✅ (fase posterior)
- `auth/register`, `auth/verificar-correo`, `auth/reenviar-codigo`, `auth/forgot-password`, `auth/reset-password`.

## 5. Plan por etapas

| Etapa | Contenido | Estado |
|---|---|---|
| 1 | Inspección y este diagnóstico | ✅ |
| 2 | Cliente HTTP común, errores, modo de datos, carga/errores en la interfaz | ✅ (ver §6) |
| 3 | Módulo completo de prueba: **Usuarios + Programas de formación** | ✅ código, pruebas y prueba en vivo |
| 4.1 | Territorio (unidades, lotes, sublotes, cultivos) | ✅ código, pruebas y prueba en vivo (con roles) |
| 4.2 | Inventario (insumos, herramientas, catálogos, movimientos, reservas de lectura) | ✅ código, pruebas y prueba en vivo (con roles) |
| 4.3 | Actividades y Calendario (pantalla idéntica a Figma) | ✅ código y pruebas; en vivo solo administrador (roles pendientes) |
| 4.4+ | Fitosanitario → Producción → Ventas/Finanzas → Sensores → Notificaciones → Wiki/Reportes | Pendiente |
| 5 | Persistencia: crear desde WPF → verificar en PostgreSQL → volver a consultar | ✅ Usuarios, Territorio e Inventario (2026-12-02); se repite en cada etapa |

## 5.1 Estado verificado el 2026-12-02

- Backend en ejecución (`node dist/main`, puerto 3000), último commit `58359a1` (añade `GET /agrovision/catalogo` y
  `GET /agrovision/catalogo/:id`). 207 endpoints expuestos en 53 controladores; `RolPermisosController` existe pero no está
  registrado en su módulo, por lo que `/rol-permisos` responde 404.
- PostgreSQL `Agrosoftbd` (contenedor `agrosoft_v2`): 55 tablas generadas por `synchronize: true` (53 entidades + tabla
  intermedia `epa_tipos_cultivos_wiki` + `spatial_ref_sys` de PostGIS). Sin migraciones. `roles` 3, `permisos` 39,
  `rol_permisos` 70. **`usuarios` = 0**: el administrador inicial no existe, lo que bloquea toda verificación en vivo
  (ver README, «Verificación en vivo»).

## 6. Configuración del escritorio

`appsettings.json` (producción) y `appsettings.Development.json` (desarrollo, `DOTNET_ENVIRONMENT=Development`):

```json
"Api":   { "BaseUrl": "http://localhost:3000/", "TimeoutSeconds": 15 },
"Auth":  { "Proveedor": "Mock" | "Api" },
"Datos": { "Modo": "Simulado" | "Api" }
```

- `Datos:Modo = Api` exige `Auth:Proveedor = Api` (sin token real no se puede consultar la API); se valida al iniciar.
- En modo API, los módulos que todavía no tienen servicio real **siguen con datos de demostración y la barra
  superior lo indica** con la etiqueta «Datos de demostración». Nunca se mezclan registros simulados y reales en
  una misma pantalla.
- Perfiles de Visual Studio (`launchSettings.json`): «Agrosoft (datos simulados)» y «Agrosoft (API NestJS)».
- Para producción solo hay que cambiar `Api:BaseUrl` (https) en `appsettings.json` o con la variable de entorno
  `Api__BaseUrl`.
