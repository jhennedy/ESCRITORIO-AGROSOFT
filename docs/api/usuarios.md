# Usuarios y programas de formación con la API de Agrosoft (NestJS)

Contrato verificado contra `Agrosoft_Backend` (`identidad/usuarios`: `UsuariosController`, `GestionUsuariosService`,
`CreateUsuarioDto`, `ActualizarUsuarioAdminDto`; `formacion/programas-formacion`: `ProgramasFormacionController`).

Implementación: `src/Agrosoft.Infrastructure/Users/ApiUsuariosService.cs` (usa `IApiClient`).
Se activa con `"Datos": { "Modo": "Api" }` + `"Auth": { "Proveedor": "Api" }`.

| Acción en el escritorio | Llamada | Autorización en el backend |
|---|---|---|
| Listar usuarios | `GET usuarios` | JWT |
| Crear usuario | `POST usuarios` | JWT (ver S1 en diagnostico-integracion.md) |
| Editar usuario | `PATCH usuarios/:id` | JWT; solo el administrador cambia correo, rol, estado, identificación… |
| Activar / desactivar | `PATCH usuarios/:id` `{ "estado": "activo" \| "inactivo" }` | Igual; no deja sin administradores ni desactivarse a sí mismo |
| Listar programas | `GET programas-formacion` | `@Permiso("usuarios.ver")` |
| Crear / editar / eliminar programa | `POST` / `PATCH :id` / `DELETE :id` | `AdminGuard` |
| Catálogo de nombres de programa | `GET programas-formacion/opciones` | Público |

## Crear usuario (`POST usuarios`)

```json
{ "nombre": "Laura", "apellido": "Gómez", "identificacion": "1087654321", "correo": "laura@agrosoft.co",
  "password": "••••••••", "rol": "APRENDIZ", "programaFormacion": "ADSO", "idFicha": 2854791 }
```

- `password`: contraseña temporal del formulario, mínimo 8 caracteres. El backend la guarda con bcrypt; el escritorio
  la envía una sola vez y la borra del formulario al terminar.
- `rol`: `APRENDIZ` o `ENCARGADO_TECNICO`. **No se puede crear `ADMINISTRADOR`** (solo el seeder del backend).
- `programaFormacion` (código del catálogo) e `idFicha` (entero) son obligatorios para `APRENDIZ`.
- Campos vacíos o nulos no se envían (`forbidNonWhitelisted`).
- Tras crear, el escritorio vuelve a leer `GET usuarios` para mostrar exactamente lo guardado en PostgreSQL.

## Programas: catálogo cerrado

El nombre de un programa es el enum `ProgramaFormacionNombre` (`ADSO`, `AGRICULTORES`). El formulario «Nuevo
Programa» acepta el código o la etiqueta («Agricultores»); cualquier otro nombre se rechaza indicando los permitidos.

| Escritorio (`ProgramaFormacion`) | Backend |
|---|---|
| `Nombre` | `nombre` (código) / `nombreLabel` (lectura) |
| `NumeroFicha` | `numeroFicha` |
| `Nivel` | `tipo` (texto libre) |
| `EnEjecucion` | `estado`: `activo` / `finalizado` |
| `FechaInicio`, `FechaFin` | `fechaInicio`, `fechaFin` (`yyyy-MM-dd`) |
| `Aprendices` | `cantidadAprendices` (al guardar) / `aprendices` (al leer: aprendices reales con esa ficha) |

En el formulario de usuario, las opciones de programa son las fichas registradas («Nombre · Ficha N»).

## Errores

Todos pasan por `ApiClient` → `ServicioDatosException` con mensaje en español:

| Respuesta | Mensaje mostrado |
|---|---|
| 400 / 409 / 403 / 404 con `message` del backend | El `message` del backend (p. ej. «Ya existe un usuario con ese correo») |
| 401 | «Tu sesión expiró…» y se vuelve al inicio de sesión |
| 404 `Cannot GET …` / 405 | «Esta función todavía no está disponible en el servidor» |
| 5xx | «El servidor de Agrosoft tuvo un problema…» |
| Sin conexión / tiempo agotado | Mensaje de conexión + botón «Reintentar» en la página |

En formularios, el error se muestra dentro del propio formulario y lo escrito no se pierde.

## Mi Perfil (`ApiPerfilService`, conectado el 2026-12-03)

Antes era simulado (solo cambiaba la sesión en memoria). Ahora guarda en PostgreSQL a través de la API, con la misma
pantalla de Figma. Implementación: `src/Agrosoft.Infrastructure/Users/ApiPerfilService.cs` (`IPerfilService`).

| Acción en Mi Perfil | Llamada | Quién puede |
|---|---|---|
| Guardar nombre, apellido y teléfono | `PATCH usuarios/:id` `{ nombre, apellido, telefono }` (id de la sesión) | Cualquier usuario, sobre sí mismo |
| Cambiar el correo | `PATCH usuarios/:id` `{ correo }` (segunda solicitud, aparte) | Solo el administrador |
| Cambiar contraseña | `PATCH usuarios/me/password` `{ passwordActual, passwordNueva }` | Cualquier usuario |
| Cambiar foto | `PATCH usuarios/:id` `{ fotoPerfil: "data:image/jpeg;base64,…" }` | Cualquier usuario |
| Quitar foto | `PATCH usuarios/:id` `{ fotoPerfil: null }` | Cualquier usuario |

- La foto llega en la respuesta del login (`usuario.fotoPerfil`) y se muestra al abrir Mi Perfil.
- Antes de enviarla, el escritorio reduce la foto a 512 px y la guarda en JPEG (`FotoPerfilCodificador`): así una imagen
  de hasta 2 MB (límite de Figma) siempre cabe en el máximo de ~1 MB del backend.
- El correo va en una solicitud aparte porque el backend rechaza **todo** el PATCH si un no administrador incluye el
  correo. Si lo rechaza, nombre/apellido/teléfono ya quedaron guardados y bajo «Correo» se lee
  «Solo el administrador puede cambiar el correo.» (decisión del usuario, 2026-12-03).

Errores del servidor (decisión del usuario: debajo del campo, con el estilo de «Las contraseñas no coinciden»):

| Mensaje del backend | Dónde se muestra |
|---|---|
| «Solo el administrador puede cambiar: correo» / «Ya existe un usuario con ese correo» | Bajo «Correo electrónico» |
| «La contraseña actual es incorrecta» | Bajo «Contraseña actual» |
| «La nueva contraseña debe ser diferente a la actual» / «…al menos 8 caracteres» | Bajo «Nueva contraseña» |
| Sin conexión, error del servidor… | Texto rojo en la barra «Descartar / Guardar cambios» o sobre los botones de la contraseña |
| Foto rechazada | Dentro del modal «Cambiar imagen» (no se cierra) |

### Verificación en vivo de Mi Perfil (2026-12-03, `Agrosoftbd`, con autorización del usuario)

El usuario inició sesión como administrador en el escritorio (modo API) e hizo las pruebas; se comprobó con `SELECT`
(sin leer contraseñas ni hashes):

| Paso | Resultado |
|---|---|
| Guardar teléfono | `usuarios.telefono` (id 1) pasó de vacío a 3556789900 (se deja así por decisión del usuario) |
| Contraseña actual incorrecta | Se vio «La contraseña actual es incorrecta» bajo el campo; `passwordActualizadoAt` sigue vacío |
| Guardar foto, cerrar sesión y volver a entrar | La foto siguió en Mi Perfil (llega en el login) |
| Quitar foto | `fotoPerfil` = null |

Antes, una prueba con las clases reales (`ApiAuthService` + `ApiPerfilService`) desde un programa de prueba confirmó
la conexión. Nota: la API corre con `nest start --watch` y se reinicia si cambia un archivo del backend; durante el reinicio
el login muestra «No se pudo conectar con el servidor de Agrosoft…».
Pendiente: el rechazo del correo para técnico/aprendiz se probó con pruebas automáticas, no en vivo.

Pendiente de Figma sin dato real: «Última modificación: hace 30 días» sigue siendo el texto fijo del prototipo
(el login devuelve `passwordActualizadoAt`; se puede usar si se aprueba).

## Verificación en vivo (2026-12-02, `Agrosoftbd`)

Desde el escritorio en modo API, con sesión de administrador, comprobado con `SELECT` (sin leer contraseñas ni hashes):

| Paso | Resultado |
|---|---|
| Lista de responsables en Territorio | Sale de `GET /usuarios` (usuarios reales) |
| Crear «Tecnico Prueba» (encargado técnico, programa ADSO) | `usuarios` id 3, `"rolId"` 3, contraseña guardada con bcrypt |
| Crear «Aprendiz Prueba» (aprendiz, programa AGRICULTORES, ficha 3225999) | `usuarios` id 4, `"rolId"` 2, `"idFicha"` 3225999 |
| Editar aprendiz (apellido y teléfono) | Actualizado; la lista lo muestra al volver a consultar |
| Desactivar aprendiz | `estado` = inactivo; su inicio de sesión muestra «Tu cuenta está inactiva o pendiente de aprobación. Contacta a un administrador.» |
| Reactivar aprendiz | `estado` = activo; inicia sesión y `"lastLoginAt"` se actualiza |
| Contraseña incorrecta | «Correo o contraseña incorrectos. Verifica tus datos e intenta de nuevo.» |
| Menú por rol | Técnico: Dashboard, Territorio, Inventario, Wiki, Reportes. Aprendiz: Dashboard, Territorio, Inventario, Wiki. Ninguno ve Usuarios (igual que el prototipo) |

Las credenciales de los usuarios de prueba se entregaron al usuario fuera del repositorio.
