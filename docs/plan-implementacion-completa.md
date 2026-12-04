# Agrosoft Escritorio: inventario del prototipo, diagnóstico y plan

Fuente: código del Figma Make "prototipo-escritorio" (`src/agrosoft/App.tsx`, `pages/*`, `components/*`, `permissions.ts`).
Roles: **A** = Administrador, **T** = Encargado técnico, **Ap** = Aprendiz. "Ver / crear-editar / eliminar / aprobar" según `canRole`.

## 1. Inventario y matriz de pantallas

| # | Módulo | Pantalla original (archivo) | Subpantallas, modales y acciones | Roles que la ven | Vista WPF | Estado |
|---|---|---|---|---|---|---|
| 1 | Acceso | Login (`Login.tsx`, modo login) | Recordarme, mostrar contraseña, errores | Público | `Modules/Auth/Views/LoginView` | Implementada |
| 2 | Acceso | Registro, verificar correo, recuperar contraseña, enlace enviado, nueva contraseña, contraseña actualizada (`Login.tsx`) | Formulario de 2 columnas, código de 6 caracteres, temporizador, reenvío | Público | `Modules/Auth/Views/LoginView` (modos en `LoginViewModel.Acceso.cs`) | Implementada: crear cuenta, verificar correo (código simulado 123456, 10 min, 5 intentos, reenvío cada 60 s), recuperar contraseña, enlace enviado, nueva contraseña y contraseña actualizada. Las solicitudes quedan en `IRegistroCuentasService` (simulado) |
| 3 | Estructura | Layout (`Layout.tsx`): menú general | Grupos por rol, Wiki EPA, Reportes, Configuración, Mi Perfil, Salir | Todos | `Modules/Shell` | Implementada |
| 4 | Estructura | Layout: menú en modo cultivo (CROP_GROUPS) y barra "Unidad · Lote · Sublote · Cultivo · Cambiar cultivo" | Se activa al elegir un cultivo en el detalle de unidad | Todos | `Modules/Shell` (`BarraCultivoViewModel`, `ContextoCultivoService`) | Implementada |
| 5 | Estructura | Barra superior, menú de usuario, cierre de sesión, asistente (`ChatAssistant.tsx`) | — | Todos | `Modules/Shell` | Implementada |
| 6 | Dashboard | Dashboard por rol (`Dashboard.tsx`, `SensorDashboard.tsx`) | KPI que navegan | A, T, Ap (uno por rol) | `Modules/Dashboard` | Implementada |
| 7 | Territorio | Unidades productivas (`UnidadesProductivas.tsx`) | Tarjetas, "Nueva unidad productiva" (formulario), aviso de guardado | A, T, Ap (crear: A, T) | `Modules/Territory/Views/UnidadesView` | Implementada |
| 8 | Territorio | Detalle de unidad (`DetalleUnidad.tsx`) | Pestañas Lotes y sublotes, Cultivos, Mapa, Rotación; formularios de unidad, lote, sublote y cultivo; eliminar; seleccionar cultivo activo; finalizar cultivo y registrar cosecha | A, T, Ap (editar: A, T; eliminar: A) | `Modules/Territory/Views/DetalleUnidadView` y formularios `LoteFormularioView`, `SubloteFormularioView`, `CultivoFormularioView` | Implementada |
| 9 | Territorio | Calendario y tareas (`Calendario.tsx`) | 4 KPI por estado, mes/lista, nueva/editar tarea, ver tarea, eliminar | A, T, Ap (crear/editar: A, T; eliminar: A) | `Modules/Territory/Views/CalendarioView` | Implementada. Como en el prototipo, solo se llega desde "Mis tareas pendientes" del Dashboard del aprendiz |
| 10 | Actividades | Actividades de campo (`Actividades.tsx`) | Tabla o calendario (mes/semana), registrar/editar, detalle con 5 pestañas, cambiar estado, uso real, reservas, servicios | A, T, Ap | — | Implementada: `Modules/Activities` (`ActividadesView` con tabla/calendario, `DetalleActividadView` como pantalla interna y `DialogosActividades`). El botón Volver cierra primero la pestaña y luego el detalle (`IVolverInterno`) |
| 11 | Fitosanitario | Contingencias (`Incidencias.tsx`) | 4 contadores, tarjetas, registrar, detalle, editar, eliminar, cambiar estado | A, T, Ap | — | Implementada (`Modules/Phytosanitary/Views/ContingenciasView`) |
| 12 | Fitosanitario | Tratamientos y Aprobaciones (`Tratamientos.tsx`) | Tabla con filtros, registrar/corregir, detalle, aprobar/rechazar con observaciones | A, T, Ap (aprobar: A) | — | Implementada (`Modules/Phytosanitary/Views/TratamientosView`) |
| 13 | Sensores | Sensores IoT (`Sensores.tsx`) | Pestañas Monitoreo, Alertas, Tipos, Conexión; registrar sensor, tipo y prueba de conexión | A, T, Ap | — | Implementada: `Modules/Sensors` (`SensoresView` con monitoreo, alertas, tipos y conexión; `DetalleSensorView` con `GraficoLineaRango`; `RegistroSensorView`). Conexión solo para el administrador, como en el prototipo |
| 14 | Inventario | Inventario (`Inventario.tsx`) | Pestañas Ítems, Movimientos, Reservas, Catálogos; registrar insumo, herramienta o activo; detalle; registrar movimiento | A, T, Ap (crear/editar: A, T) | `Modules/Inventory/Views/InventarioView` | Implementada (`Modules/Inventory`: ítems, formulario, detalles, movimientos, reservas y catálogos) |
| 15 | Producción | Cosechas (`Cosechas.tsx`) | 4 KPI, tabla, registrar/editar, observaciones, eliminar | A, T, Ap | — | Implementada (`Modules/Production/Views/CosechasView`) |
| 16 | Ventas | Ventas y clientes (`Ventas.tsx`, `SalesInvoice.tsx`) | KPI, tabla con filtros, nueva venta con líneas, detalle con pagos y anulación, factura con QR, clientes | A, T | — | Implementada (`Modules/Sales`: lista, nueva venta, detalle y factura) |
| 17 | Finanzas | Finanzas (`Finanzas.tsx`) | 4 KPI, tabla con filtros, registrar transacción | A | — | Implementada (`Modules/Finance/Views/FinanzasView`) |
| 18 | Finanzas | Registrar transacción (`RegistrarTransaccion.tsx`) | Formulario | A | — | Implementada (`RegistrarTransaccionView`) |
| 19 | Finanzas | Metas de producción (`MetasProduccion.tsx`) | Avance mensual | A | — | Implementada (`MetasView`) |
| 20 | Usuarios | Usuarios y Programas (`Usuarios.tsx`, `Formacion.tsx`→`TabProgramas`) | Búsqueda y filtros, crear, editar, activar/desactivar; programas: crear, editar, eliminar | A | — | Implementada (`Modules/Users/Views/UsuariosView`) |
| 21 | Wiki | Wiki EPA (`WikiAgronomica.tsx`) | Búsqueda, 3 filtros, tabla, artículo, nuevo/editar, eliminar, enlace a Wikipedia | A, T, Ap (crear/editar: A, T; eliminar: A) | — | Implementada (`Modules/Wiki`) |
| 22 | Reportes | Reportes (`Reportes.tsx`) | 3 tipos, fechas y unidad con validación, vista previa, PDF con páginas | A, T | — | Implementada (`Modules/Reports`) |
| 23 | General | Notificaciones (`Notificaciones.tsx`) | Filtros, marcar como leída o todas | Todos | — | Implementada (`NotificacionesView`) |
| 24 | General | Mi Perfil (`Perfil.tsx`) | Editar datos con validación, foto, cambiar contraseña, aviso de cambios sin guardar | Todos | — | Implementada (`PerfilView`) |
| 25 | General | Configuración (`Configuracion.tsx`) | Preferencias, notificaciones (interruptores), sistema (solo A) | Todos | — | Implementada (`ConfiguracionView`) |
| 26 | Común | Sin acceso (`RolesPermisos.tsx` → `NoAccess`) | — | Todos | `Modules/Common/Views/NoAccessView` | Implementada |
| 27 | Seguridad | Roles y permisos (`RolesPermisos.tsx`) | 3 tarjetas de rol | Ningún rol (oculta en el prototipo) | — | No aplica |
| 28 | — | Historial, Evidencias, Formación como página (`Historial.tsx`, `Evidencias.tsx`, `Formacion.tsx`) | — | Sin ruta en el menú ni en otras pantallas del prototipo | — | No accesibles en el prototipo |

Todas las pantallas accesibles del prototipo están implementadas. "Módulo pendiente" solo queda como respaldo para páginas sin registrar (Roles y permisos, oculta en el prototipo).

## 2. Diagnóstico del desplazamiento (scroll)

Medido en la aplicación: con la rueda del mouse, el Dashboard sí se desplaza sobre todas sus zonas. Las causas que rompen el scroll son estructurales y afectan al resto de pantallas:

1. **Ventana de tamaño fijo, 1366 × 820, con mínimo de 1100 × 700.** En portátiles de 1366 × 768 o con escalado del 125 % (área útil de unos 1093 × 590), la ventana es más alta que la pantalla. La parte inferior queda fuera de la vista, y el `ScrollViewer` no se desplaza porque cree que todo cabe.
2. **Desplazamiento horizontal desactivado** (`HorizontalScrollBarVisibility="Disabled"` en el contenedor de páginas). Las tablas del prototipo tienen anchos mínimos de 720 a 1280 px y se cortan en lugar de desplazarse.
3. **Controles con `ScrollViewer` propio** (tablas `DataGrid`, listas, cuadros de texto multilínea). Marcan el evento de la rueda como atendido aunque no puedan desplazarse más, y la página deja de moverse cuando el puntero está encima.
4. **Modales y formularios largos sin desplazamiento propio.** El prototipo usa `max-height: 90vh; overflow-y: auto`.
5. **Login:** el panel izquierdo es fijo y no se adapta a ventanas bajas.

Corrección:
- La ventana se dimensiona según el área de trabajo y usa mínimos menores.
- El contenedor de páginas permite desplazamiento horizontal cuando hace falta.
- Un comportamiento compartido (`ScrollAssist`) reenvía la rueda al contenedor padre cuando el control interno ya no puede desplazarse.
- Los diálogos tienen una altura máxima del 90 % y desplazamiento propio.
- Las tablas se envuelven en un contenedor con desplazamiento horizontal.

### Estado de la corrección (paso 2)

| Causa | Corrección | Verificación |
|---|---|---|
| 1. Ventana más alta que la pantalla | `Modules/Shell/DimensionesVentana`: la ventana mide como máximo el 95 % del área de trabajo; mínimo 1000 × 600 | Pruebas unitarias con monitores de 1536 × 912, 1366 × 728, 1093 × 590 y 800 × 500 |
| 2. Tablas anchas cortadas | Estilo `Tabla` (`Themes/Controls/Tables.xaml`) con desplazamiento horizontal propio, igual que `overflow-x: auto` del prototipo | Se comprobará con el primer módulo que tenga tablas |
| 3. La rueda se bloquea sobre tablas y áreas de texto | `ScrollAssist.ReenviarRueda` aplicado en tablas, campos, áreas de texto y contenedores horizontales | Se comprobará con el primer módulo que tenga tablas |
| 4. Modales sin desplazamiento | Capa de modales del Shell con alto máximo del 90 % y desplazamiento propio | Se comprobará con el primer modal |
| 5. Login en ventanas bajas o estrechas | Panel izquierdo desplazable; formulario con `max-width: 440` en vez de ancho fijo | Comprobado con la rueda a 1000 × 600 y en captura |
| Nueva: la página nueva se abría a media altura | `ScrollAssist.IrArribaCon`: el contenedor vuelve arriba al navegar (`window.scrollTo(0, 0)` del prototipo) | Comprobado: el Dashboard se desplaza al 100 % y, tras ir a otra página y volver, empieza en 0 % |

## 3. Plan de implementación

1. **Infraestructura compartida.**
   - Estilos de formularios (campo, selector, fecha, área de texto, etiqueta, ayuda, error), botones, insignias, pestañas, tarjetas, KPI, tablas con encabezados filtrables y estado vacío.
   - Servicios de diálogos modales y de avisos (toast) en el Shell.
   - Corrección del scroll.
2. **Datos simulados por módulo.**
   - En Core: modelos y contratos. En Infrastructure: servicios `Demo*` en memoria, con los datos de `mock.ts` y de cada página.
   - Todas las operaciones simuladas quedan identificadas y listas para cambiarse por la API.
3. **Módulos**, en el orden en que se llega a ellos desde el menú: Territorio (unidades, detalle y modo cultivo), Calendario, Inventario, Wiki, Reportes, Finanzas, Metas, Usuarios y Programas, Notificaciones, Perfil, Configuración, Fitosanitario, Actividades, Sensores, Cosechas y Ventas.
4. **Acceso:** registro y recuperación de contraseña.
5. **Validación:** pruebas por módulo y recorrido por rol con capturas.

El estado de cada fila de la matriz se actualiza en este documento a medida que avanza la implementación.

## Integración con la API NestJS (PostgreSQL)

Diagnóstico completo, matriz de endpoints por módulo y observaciones de seguridad del backend:
[`docs/api/diagnostico-integracion.md`](api/diagnostico-integracion.md).

| Módulo | Servicio real | Estado |
|---|---|---|
| Autenticación | `ApiAuthService` | Conectado (`POST auth/login`) |
| Usuarios y programas de formación | `ApiUsuariosService` ([contrato](api/usuarios.md)) | Conectado (Etapa 3); pendiente prueba en vivo con PostgreSQL |
| Territorio (unidades, lotes, sublotes, cultivos) | `ApiTerritorioService` ([contrato](api/territorio.md)) | Conectado (Etapa 4.1); pendiente prueba en vivo con PostgreSQL |
| Resto de módulos | `Demo*Service` | Simulados; en modo API la página muestra «Datos de demostración» |
