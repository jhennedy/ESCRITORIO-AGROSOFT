# Agrosoft Escritorio

Aplicación de escritorio (WPF, .NET 10, MVVM) del sistema Agrosoft para la gestión de una unidad agropecuaria:
territorio y cultivos, actividades, inventario, fitosanitario, producción, ventas, finanzas, sensores IoT, wiki y reportes.
Replica el prototipo de Figma Make «prototipo-escritorio» y comparte los datos con la aplicación web a través de la API.

## Arquitectura

```
Agrosoft Escritorio (WPF) ──HttpClient + JWT──▶ API NestJS (Agrosoft_Backend) ──TypeORM──▶ PostgreSQL + PostGIS
Agrosoft Web (React)      ──Axios + JWT──────▶        (misma API)                          (base Agrosoftbd)
```

- El escritorio **nunca** se conecta a PostgreSQL: no tiene cadena de conexión ni credenciales de base de datos.
- Escritorio y web comparten los mismos datos porque los dos pasan por la misma API.
- La API decide la autorización (guards globales JWT → Roles → Permisos). El escritorio oculta botones según el rol
  como el prototipo, pero no confía en ello: si la API responde 403 se muestra «No tienes permiso para realizar esta acción».

## Estructura de carpetas

```
Agrosoft.sln
├─ src/
│  ├─ Agrosoft.Core/            Dominio: modelos, interfaces de servicios (I*Service), Result/Error, permisos por rol.
│  ├─ Agrosoft.Infrastructure/  Implementaciones: cliente HTTP, DTOs y mapeos de la API, servicios Api* y Demo*,
│  │                            sesión en memoria, preferencias locales, configuración y registro de dependencias.
│  └─ Agrosoft.Desktop/         Presentación WPF: Views (XAML), ViewModels (CommunityToolkit.Mvvm), navegación,
│                               temas y controles. Modules/<Módulo>/{Views,ViewModels}.
├─ tests/                       xUnit: Core.Tests, Infrastructure.Tests (contratos de la API con respuestas falsas),
│                               Desktop.Tests (ViewModels y navegación).
├─ docs/                        Plan de pantallas y documentación de la API (docs/api/*.md).
└─ tools/                       Utilidades de desarrollo (generación de iconos).
```

### Responsabilidad de cada capa

| Capa | Responsabilidad | No debe |
|---|---|---|
| Core | Modelos del dominio e interfaces (`ITerritorioService`, `IUsuariosService`…), reglas puras (cálculo de polígonos, permisos del prototipo) | Conocer HTTP, JSON ni WPF |
| Infrastructure | Hablar con la API (`IApiClient`), traducir DTOs ↔ modelos, traducir errores HTTP a mensajes, datos simulados | Contener lógica de pantalla |
| Desktop | Pantallas, ViewModels, navegación y diálogos. Solo usa las interfaces de Core | Contener URLs, JSON o SQL |

## Integración con la API

| Pieza | Archivo | Función |
|---|---|---|
| Configuración | `Infrastructure/Configuration/ApiOptions.cs` | `Api:BaseUrl` y `Api:TimeoutSeconds`, validados al iniciar |
| Cliente HTTP único | `HttpClient` con nombre `AgrosoftApi` (`IHttpClientFactory`) | URL base, tiempo de espera, `Accept: application/json` |
| Token | `Infrastructure/Api/AuthHeaderHandler.cs` | Agrega `Authorization: Bearer <JWT>` a cada solicitud |
| Cliente tipado | `Infrastructure/Api/ApiClient.cs` (`IApiClient`) | GET/POST/PATCH/PUT/DELETE, JSON camelCase sin nulos, errores HTTP → mensajes en español, 401 → cierra la sesión |
| Rutas | `Infrastructure/Api/ApiEndpoints.cs` | Todas las rutas relativas en un solo lugar |
| Origen de datos | `Infrastructure/Api/OrigenDatos.cs` | Registra cada módulo como simulado o conectado y marca «Datos de demostración» en la interfaz |

### Configuración (`src/Agrosoft.Desktop/appsettings.json`)

```json
"Api":   { "BaseUrl": "http://localhost:3000/", "TimeoutSeconds": 15 },
"Auth":  { "Proveedor": "Mock" },
"Datos": { "Modo": "Simulado" }
```

- `Auth:Proveedor`: `Mock` (usuarios de prueba en memoria) o `Api` (login real).
- `Datos:Modo`: `Simulado` o `Api`. `Api` exige `Auth:Proveedor = Api` (sin token real la API rechaza todo); se valida al iniciar.
- Cualquier valor se puede sobrescribir con variables de entorno: `Api__BaseUrl`, `Auth__Proveedor`, `Datos__Modo`.
- No hay credenciales en estos archivos. La contraseña `Mock:ContrasenaDesarrollo` solo sirve para los usuarios simulados.
  Los secretos locales van en `appsettings.*.local.json` o `.env`, ambos ignorados por Git.

## Cómo ejecutar

Requisitos: SDK de .NET 10 en Windows.

```powershell
dotnet build Agrosoft.sln
dotnet test Agrosoft.sln
```

### Modo simulado (sin backend)

```powershell
dotnet run --project src/Agrosoft.Desktop --launch-profile "Agrosoft (datos simulados)"
```

Usuarios de prueba del prototipo con la contraseña de desarrollo de `appsettings.json`. Los cambios solo duran mientras la
aplicación está abierta.

### Conectado a NestJS

1. Iniciar PostgreSQL: contenedor Docker `agrosoft_v2` (`docker compose up -d` en `Agrosoft_Backend`).
2. Iniciar la API: `npm run start:dev` en `Agrosoft_Backend` (puerto 3000).
3. Ejecutar el escritorio con el perfil de la API:

```powershell
dotnet run --project src/Agrosoft.Desktop --launch-profile "Agrosoft (API NestJS)"
```

En Visual Studio se eligen los mismos perfiles junto al botón de inicio. Para otro servidor basta con cambiar `Api:BaseUrl`
(o la variable de entorno `Api__BaseUrl`).

## Autenticación y JWT

1. `POST /auth/login` con `{ email, password }` (`ApiAuthService`). La respuesta trae `{ token, usuario }`.
2. El token se guarda **solo en memoria** (`SessionService`); nunca se escribe en disco ni en los registros.
3. `AuthHeaderHandler` lo envía como `Bearer` en cada solicitud.
4. Si la API responde 401 (token vencido o revocado), se descarta la sesión y la ventana vuelve al inicio de sesión.
5. Cerrar sesión descarta el token local (el backend usa JWT sin estado y no tiene `/auth/logout`). No hay renovación
   automática del token: al vencer (`JWT_EXPIRES_IN` del backend) hay que volver a iniciar sesión.

Detalles: [docs/api/autenticacion.md](docs/api/autenticacion.md).

## Estado de los módulos

«Implementado» significa que en modo API el módulo usa solo la API (nunca datos simulados) y que su contrato está cubierto por
pruebas automáticas. «Verificado en PostgreSQL» significa que se creó, consultó, editó y eliminó desde el escritorio y se
comprobó en la base.

| Módulo | Servicio real | Estado | Verificado en PostgreSQL |
|---|---|---|---|
| Autenticación | `ApiAuthService` | Implementado | ✅ 2026-12-02 (3 roles, cuenta inactiva, contraseña incorrecta) |
| Usuarios y programas de formación | `ApiUsuariosService` ([contrato](docs/api/usuarios.md)) | Implementado | ✅ 2026-12-02 |
| Mi Perfil: datos, correo (admin), contraseña y foto | `ApiPerfilService` ([contrato](docs/api/usuarios.md#mi-perfil-apiperfilservice-conectado-el-2026-12-03)) | Implementado (2026-12-03) | ✅ 2026-12-03 (administrador: teléfono, contraseña incorrecta, foto) |
| Registro de cuentas con código por correo | `ApiRegistroCuentasService` ([contrato](docs/api/autenticacion.md#registro-de-cuentas-apiregistrocuentasservice-conectado-el-2026-12-03)) | Implementado (2026-12-03; diferencias RG1–RG5) | ✅ 2026-12-03 (registro, código por correo, verificación e inicio de sesión) |
| Recuperación de contraseña (código por correo, se restablece en el escritorio) | `ApiRecuperacionContrasenaService` ([contrato](docs/api/autenticacion.md#recuperación-de-contraseña-apirecuperacioncontrasenaservice)) | Implementado (2026-12-03) | Pendiente (envía un correo real) |
| Territorio: unidades, lotes, sublotes, cultivos | `ApiTerritorioService` ([contrato](docs/api/territorio.md)) | Implementado | ✅ 2026-12-02 (y roles) |
| Inventario: insumos, herramientas, catálogos, movimientos, reservas (lectura) | `ApiInventarioService`, `ApiReservasInventarioService`, `ApiMovimientosInventarioService` ([contrato](docs/api/inventario.md)) | Implementado | ✅ 2026-12-02 (y roles) |
| Actividades y Calendario | `ApiActividadesService`, `ApiTareasService` ([contrato](docs/api/actividades.md)) | Implementado (igual a Figma; AC5 resuelto, pendientes AC1–AC4) | ✅ 2026-12-02 (administrador) |
| Fitosanitario, Cosechas, Ventas, Finanzas, Notificaciones | `ApiFitosanitarioService`, `ApiCosechasService` ([contrato](docs/api/produccion.md)), `ApiVentasService`, `ApiFinanzasService`, `ApiNotificacionesService` | Implementado | ✅ 2026-12-03 (lectura; cosechas también crear y eliminar) |
| Wiki: fichas propias (EPA) + catálogo de AgroVisión (solo lectura) | `ApiWikiService` ([contrato](docs/api/wiki.md)) | Implementado (AgroVisión 2026-12-03; pendientes WI1–WI2) | Pendiente (AgroVisión) |
| Reportes: ventas, producción e inventario | `ApiReportesService` ([contrato](docs/api/reportes.md)) | Implementado (2026-12-03, calculado en el escritorio; la descarga del PDF sigue simulada) | Pendiente |
| Sensores IoT: monitoreo, detalle, alertas, registro, tipos y conexión (+ puente MQTT del backend y firmware ESP32) | `ApiSensoresService` ([contrato y puesta en marcha](docs/api/sensores.md)) | Implementado (2026-12-04; pendientes SE1–SE2) | ✅ 2026-12-04 (placa ESP32 → EMQX → backend: 12 sensores, estado del broker y escuchar tópico) |
| Dashboard (administrador, técnico y aprendiz) + estado de sensores en la barra superior | `ApiDashboardService` ([origen de los datos](docs/api/dashboard.md)) | Implementado (2026-12-04; pendiente DB1) | ✅ 2026-12-04 (administrador, con la estación en vivo); técnico y aprendiz pendientes |

Matriz completa de endpoints por módulo y lo que falta en el backend:
[docs/api/diagnostico-integracion.md](docs/api/diagnostico-integracion.md).

### Verificación en vivo

**Estado (2026-12-02):** el administrador inicial ya existe (creado por `AdminSeeder` desde el `.env` del backend) y el
inicio de sesión real funciona con el perfil «Agrosoft (API NestJS)». La verificación en PostgreSQL de cada módulo
(crear, consultar, editar y eliminar desde el escritorio y comprobar con `SELECT`) se hace con una sesión abierta en el
escritorio; Claude nunca lee el `.env` ni inserta usuarios directamente en la base.

Resultados por módulo: [Usuarios](docs/api/usuarios.md#verificación-en-vivo-2026-12-02-agrosoftbd),
[Territorio](docs/api/territorio.md#verificación-en-vivo-2026-12-02-administrador-agrosoftbd),
[Inventario](docs/api/inventario.md#verificación-en-vivo-2026-12-02-agrosoftbd),
[Actividades](docs/api/actividades.md#verificación-en-vivo-2026-12-02-administrador-agrosoftbd).

Comprobar en la base (solo lectura):

```powershell
docker exec agrosoft_v2 psql -U postgres -d Agrosoftbd -c 'select id, nombre, stock_presentacion, estado from insumos'
```

> Las columnas de `insumos` están en snake_case (`stock_presentacion`); las de `movimientos_insumos` y `categorias` en
> camelCase entre comillas (`"insumoId"`, `"createdAt"`).

## Pruebas

| Proyecto | Pruebas | Qué cubren |
|---|---|---|
| `Agrosoft.Core.Tests` | 46 | Validación de login, permisos por rol, cálculo de polígonos, modelos |
| `Agrosoft.Infrastructure.Tests` | 186 | Cliente HTTP y errores, login real, modo de datos, contratos de Usuarios, Territorio, Inventario y Actividades con respuestas que imitan a NestJS |
| `Agrosoft.Desktop.Tests` | 225 | ViewModels de todos los módulos (y de Territorio, Inventario y Actividades con datos reales), navegación, permisos por rol, etiqueta «Datos de demostración» y selección accesible de opciones |

Última ejecución (2026-12-03): **537 de 537 correctas**.

## Seguridad

- Nunca se versionan `.env`, contraseñas, tokens ni claves (ver `.gitignore`).
- Ningún DTO del escritorio lee `passwordHash`; los cuerpos con contraseña ocultan su valor en `ToString()`.
- Observaciones sobre el backend (no corregidas: requieren autorización) en `docs/api/diagnostico-integracion.md` §2.
