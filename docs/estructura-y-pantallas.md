# Agrosoft Escritorio: estructura y pantallas por rol

Referencia visual y funcional: prototipo de Figma Make "prototipo-escritorio" (`src/agrosoft/*` del Make).
Los permisos replican `permissions.ts` y el menú replica `Layout.tsx`.

## Proyectos

| Proyecto | Contenido |
|---|---|
| `Agrosoft.Core` | Dominio sin dependencias: usuarios y roles, permisos, autenticación, contratos de servicios. |
| `Agrosoft.Infrastructure` | Implementaciones: API NestJS (`Api/`), autenticación simulada y real (`Auth/`), sesión, preferencias y datos de demostración (`Dashboard/`, `Notifications/`). |
| `Agrosoft.Desktop` | Aplicación WPF (MVVM). |

## Organización de `Agrosoft.Desktop`

| Carpeta | Qué contiene |
|---|---|
| `Modules/<Módulo>/Views` y `ViewModels` | Pantallas de cada módulo. Si un módulo cambia según el rol, tiene una subcarpeta por rol: `Administrador/`, `Tecnico/`, `Aprendiz/` y `Shared/` para lo común. |
| `Modules/Auth` | Inicio de sesión. |
| `Modules/Shell` | Estructura tras iniciar sesión: ventana, menú lateral, barra superior, asistente virtual y diálogo de cierre de sesión. |
| `Modules/Dashboard` | Dashboard: un contenedor (`DashboardView`) que elige la vista del rol. |
| `Modules/Common` | Páginas comunes a todos los roles: "Sin acceso" y "Módulo pendiente". |
| `Navigation` | Páginas (`PageKey`, `PageCatalog`), menú (`NavigationCatalog`), navegación, control de acceso (`PageFactory`) y relación ViewModel → Vista (`ViewTemplates.xaml`). |
| `Shared` | Componentes reutilizables: controles (íconos, gráficas), convertidores y clases base de ViewModels. |
| `Themes` | Recursos visuales: colores, tipografías, medidas, íconos Lucide y estilos de controles. |
| `Assets` | Fuentes Inter y Outfit, logotipos e imágenes del prototipo. |
| `Configuration` | Registro de servicios en el contenedor de dependencias. |

## Pantallas implementadas

| Pantalla | Archivos | Rol |
|---|---|---|
| Inicio de sesión | `Modules/Auth/Views/LoginView.xaml` | Todos (antes de iniciar sesión) |
| Menú lateral | `Modules/Shell/Views/SidebarView.xaml` | Todos; las opciones se filtran por rol |
| Barra superior | `Modules/Shell/Views/HeaderView.xaml` | Todos; "Conectando…" solo en el Dashboard del administrador |
| Asistente virtual | `Modules/Shell/Views/AsistenteView.xaml` | Todos (respuesta simulada, como en el prototipo) |
| Diálogo "¿Cerrar sesión?" | `Modules/Shell/Views/ShellView.xaml` | Todos |
| Dashboard del administrador | `Modules/Dashboard/Views/Administrador/` | Administrador |
| Dashboard del encargado técnico | `Modules/Dashboard/Views/Tecnico/` | Encargado técnico |
| Dashboard del aprendiz | `Modules/Dashboard/Views/Aprendiz/` | Aprendiz |
| Sin acceso | `Modules/Common/Views/NoAccessView.xaml` | Todos, cuando el rol no puede ver la página |
| Módulo pendiente | `Modules/Common/Views/ModuloPendienteView.xaml` | Todos, en los módulos aún no implementados |

## Menú lateral por rol (modo general)

| Opción | Administrador | Encargado técnico | Aprendiz |
|---|:-:|:-:|:-:|
| Dashboard | ✔ | ✔ | ✔ |
| Territorio y cultivo | ✔ | ✔ | ✔ |
| Inventario | ✔ | ✔ | ✔ |
| Finanzas y metas | ✔ | | |
| Usuarios | ✔ | | |
| Wiki EPA | ✔ | ✔ | ✔ |
| Reportes | ✔ | ✔ | |
| Configuración, Mi Perfil, Salir | ✔ | ✔ | ✔ |

"Roles y permisos" no se muestra a ningún rol, igual que en el prototipo.

## Pantallas pendientes (definidas en el prototipo)

Al abrirlas se muestra la página "Módulo pendiente", siempre que el rol tenga permiso; si no lo tiene, se muestra "Sin acceso".

| Pantalla del prototipo | Módulo | Administrador | Encargado técnico | Aprendiz |
|---|---|:-:|:-:|:-:|
| Unidades Productivas y detalle de unidad | Territorio | ✔ | ✔ | ✔ |
| Calendario y Tareas | Territorio | ✔ | ✔ | ✔ |
| Actividades y Evidencias | Actividades | ✔ | ✔ | ✔ |
| Contingencias y Tratamientos | Fitosanitario | ✔ | ✔ | ✔ |
| Sensores IoT | Sensores | ✔ | ✔ | ✔ |
| Inventario (registrar y detalle de insumo o herramienta) | Inventario | ✔ | ✔ | ✔ |
| Cosechas | Producción | ✔ | ✔ | ✔ |
| Ventas (nueva venta, detalle y factura) | Ventas | ✔ | ✔ | |
| Finanzas, registrar transacción y metas de producción | Finanzas | ✔ | | |
| Usuarios y Formación | Usuarios | ✔ | | |
| Wiki EPA | Wiki | ✔ | ✔ | ✔ |
| Reportes | Reportes | ✔ | ✔ | |
| Notificaciones, Historial, Mi Perfil y Configuración | Sin módulo | ✔ | ✔ | ✔ |
| Registro, verificación de correo y recuperación de contraseña | Inicio de sesión | Público | Público | Público |
| Modo "cultivo activo" del menú (CROP_GROUPS) y barra de contexto | Territorio | | | |

## Datos de demostración

Los datos de los Dashboards y el contador de notificaciones (3) son los del prototipo (`mock.ts` y `SensorDashboard.tsx`).
Vienen de `DemoDashboardService` y `DemoNotificacionesService` hasta que el backend ofrezca esos datos.
Cada Dashboard indica que muestra datos de demostración.

## Diferencias intencionales con el prototipo

- En el login se muestra un aviso de "Modo desarrollo" cuando la autenticación es simulada, para que no se use por error en producción.
- Con ventanas estrechas, las 4 tarjetas de variables del Dashboard del administrador pasan a 2 × 2 para que los nombres no se corten.
- WPF no permite espaciado entre letras (`letter-spacing`) ni algunas animaciones CSS, por lo que no se replican.
