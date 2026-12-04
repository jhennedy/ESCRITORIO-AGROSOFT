# Autenticación con la API de Agrosoft (NestJS)

Contrato que consume Agrosoft Escritorio, verificado contra `Agrosoft_Backend`
(módulo `identidad/usuarios`: `AuthController` y `LoginUseCase`).

Implementación en el escritorio: `src/Agrosoft.Infrastructure/Auth/ApiAuthService.cs`.
Se activa con `"Auth": { "Proveedor": "Api" }` en `appsettings.json` y `Api:BaseUrl` apuntando a la API.

## POST `auth/login`

Solicitud:

```json
{ "email": "admin@agrosoft.co", "password": "••••••" }
```

El backend usa `ValidationPipe` con `forbidNonWhitelisted`: no se debe enviar ningún otro campo.

Respuesta exitosa (201):

```json
{
  "token": "<JWT, caduca en 24 h>",
  "usuario": {
    "id": 7,
    "nombre": "Carlos",
    "apellido": "Mendoza",
    "correo": "admin@agrosoft.co",
    "telefono": "3101234567",
    "identificacion": "1023456789",
    "estado": "activo",
    "rol": "ADMINISTRADOR",
    "rolLabel": "Administrador",
    "fotoPerfil": null,
    "passwordActualizadoAt": null
  }
}
```

- La expiración de la sesión se toma del claim `exp` del JWT (solo informativo; la API valida el token).
- El token se guarda únicamente en memoria (`SessionService`) y se envía como `Authorization: Bearer` (`AuthHeaderHandler`).

### Roles

| Backend (`RolNombre`) | Escritorio (`Rol`) |
|---|---|
| `ADMINISTRADOR` | `Administrador` |
| `ENCARGADO_TECNICO` | `Tecnico` |
| `APRENDIZ` | `Aprendiz` |

Un usuario con `rol: null` no puede entrar (error `auth.rol_no_asignado`).

### Errores

| Respuesta del backend | Error en el escritorio |
|---|---|
| 401 `"Credenciales inválidas"` | `auth.credenciales_invalidas` |
| 401 `"Debes verificar tu correo…"` | `auth.correo_no_verificado` |
| 401 `"Tu cuenta está pendiente de aprobación…"` | `auth.pendiente_aprobacion` |
| 401 `"Tu cuenta está inactiva…"` | `auth.cuenta_inactiva` |
| 400 (validación) | `auth.credenciales_invalidas` |
| 404 / 405 | `auth.endpoint_no_disponible` (revisar `Api:BaseUrl`) |
| 5xx | `auth.error_servidor` |
| Sin conexión / tiempo agotado | `auth.servidor_no_disponible` / `auth.tiempo_agotado` |

El backend responde 401 en todos los rechazos de inicio de sesión; el escritorio los distingue por el texto de
`message`. Si el backend cambia esos textos, el mensaje mostrado será el genérico de credenciales inválidas.

## Cierre de sesión

El backend usa JWT sin estado y no expone `auth/logout`: el escritorio solo descarta el token local.

## Registro de cuentas (`ApiRegistroCuentasService`, conectado el 2026-12-03)

Mismas pantallas y textos de Figma («Crear cuenta» → «Verifica tu correo» → inicio de sesión con «Correo verificado…»).
En modo API se oculta «Simulación: usa el código 123456. No se envían correos reales.»

| Paso | Llamada (pública, sin token) | Qué hace el backend |
|---|---|---|
| «Crear cuenta» | `POST auth/register` (CreateUsuarioDto) | Crea la cuenta con estado `pendiente` y envía un código de 6 caracteres por correo (vence en 10 min) |
| «Verificar» | `POST auth/verificar-correo` `{ correo, codigo }` | Si el código es correcto, el Aprendiz queda `activo` y el Encargado técnico `por_aprobar` (RG3, cambio del 2026-12-04); máximo 5 intentos |
| «Reenviar correo» | `POST auth/reenviar-codigo` `{ correo }` | Código nuevo; 429 si no han pasado 60 s |

Correspondencias del formulario: rol «Aprendiz» → `APRENDIZ`, «Encargado técnico» → `ENCARGADO_TECNICO`;
programa «Análisis y desarrollo de software» → `ADSO`, «Agricultores» → `AGRICULTORES`; ficha → entero; teléfono e
identificación sin espacios; foto reducida a 512 px en JPEG (data URL). Los mensajes del servidor («Código incorrecto. Te
quedan N intento(s).», «El código no es válido o ya venció…», «Espera 60 segundos…») son los mismos de Figma y se muestran
tal cual. «Ya existe un usuario con ese correo» se muestra como el texto de Figma «Este correo ya está registrado. Intenta
iniciar sesión.», en el formulario (con la API el correo se comprueba al crear la cuenta, no al verificar).

Requisito: el backend necesita el correo SMTP configurado en su `.env`; si no puede enviar, responde 503 y se muestra
«No pudimos enviar el correo de verificación…».

### Diferencias con Figma y decisiones del usuario (2026-12-03)

| # | Diferencia | Qué hace hoy el escritorio |
|---|---|---|
| RG1 | Figma deja la identificación opcional; el backend la exige y en la base es única | **Decidido: obligatoria.** Si está vacía: «La identificación es obligatoria.» |
| RG2 | Figma deja programa y ficha opcionales; el backend los exige para Aprendiz | **Decidido: se exigen.** «El programa de formación es obligatorio para un Aprendiz.» / «El ID de ficha es obligatorio para un Aprendiz.» |
| RG3 | Figma dice «Tu solicitud será revisada por un administrador antes de activar el acceso.», pero el backend activaba la cuenta al verificar el correo | **Corregido en el backend:** al verificar, `estado` = `por_aprobar` y el servidor responde «Correo verificado. Un administrador revisará tu solicitud antes de activar el acceso.»; el login de esa cuenta responde 401 «Tu cuenta está pendiente de aprobación…». El administrador la ve como «Inactivo» en Usuarios y la activa con «Activar». En modo API el aviso tras verificar dice ese mismo texto (en lugar de «Ya puedes iniciar sesión con tu cuenta.») |
| RG4 | ~~El backend no comprobaba la identificación repetida: la base la rechazaba y el registro respondía 500 («El servidor de Agrosoft tuvo un problema…»)~~ | **Corregido en el backend el 2026-12-03** (autorizado por el usuario): `CrearUsuarioUseCase` y `VerificacionCorreoService` responden 409 «Ya existe un usuario con esa identificación» (nuevo `UsuarioRepository.buscarPorIdentificacion`, incluye borrados lógicos; prueba `crear-usuario.usecase.spec.ts`) |
| RG5 | El backend nunca guardaba `emailVerifiedAt` (`UsuarioTypeOrmRepository.aOrm` no lo incluía) | **Corregido en el backend.** Las cuentas verificadas antes del arreglo (id 6) siguen con la fecha vacía |

### Verificación en vivo del registro (2026-12-03, `Agrosoftbd`, con autorización del usuario)

| Paso | Resultado |
|---|---|
| «Crear cuenta» con una identificación ya usada | Antes del arreglo: 500 por la restricción única (no se creó nada). Después: 409 con el mensaje claro (comprobado con `POST auth/register`) |
| «Crear cuenta» con el correo real del usuario | Cuenta id 6 creada (aprendiz, ADSO, ficha) y código recibido por correo |
| «Verificar» con el código del correo | `estado` = activo |
| Iniciar sesión con la cuenta nueva | `"lastLoginAt"` actualizado |

## Recuperación de contraseña (`ApiRecuperacionContrasenaService`)

Decisión del usuario (2026-12-03): la contraseña se restablece **dentro del escritorio** con un código del correo, sin
afectar a la web (que sigue usando su enlace).

| Paso (escritorio, modo API) | Llamada / qué ocurre |
|---|---|
| «Enviar enlace» | `POST auth/forgot-password` `{ email }` (público, sin cambios para la web). Mismo mensaje exista o no la cuenta. El correo trae el enlace de la web (30 min) **y** un código de 6 caracteres (10 min, 5 intentos) |
| «¡Correo enviado!» → **«Ingresar el código»** | Sustituye a «Abrir enlace de recuperación de prueba» (que solo existe en modo simulado) |
| «Nueva contraseña» | 6 casillas «Código del correo» (estilo de «Verifica tu correo») + los dos campos de Figma |
| «Restablecer contraseña» | `POST auth/reset-password-codigo` `{ email, codigo, passwordNueva }` (ruta nueva, solo la usa el escritorio) |
| «¡Contraseña actualizada!» | Igual que Figma; se oculta «Resultado simulado…» |

Mensajes del servidor (se muestran tal cual): «Código incorrecto. Te quedan N intento(s).», «El código no es válido o ya
venció. Solicita uno nuevo.», «Demasiados intentos fallidos. Solicita un código nuevo.». Si faltan caracteres del código
el escritorio muestra «Escribe los 6 caracteres del código que llegó a tu correo.» sin llamar al servidor.

Al usar el código se anula el enlace de la misma solicitud, y al usar el enlace en la web se anula el código.

### Efecto en la web

Ninguno en pantallas ni llamadas: `forgot-password` y `reset-password` `{ token, passwordNueva }` siguen iguales. Solo
el correo de recuperación agrega el código («Si usas Agrosoft Escritorio, escribe este código»). La base no cambia de
estructura: el código se guarda como hash en `mail_codes` con `tipo = recuperacion_codigo`.

### Cambios en el backend (autorizados el 2026-12-03, sin commit)

| Archivo | Cambio |
|---|---|
| `aplication/codigo-correo.ts` (nuevo) | Generar el código de 6 caracteres y su hash |
| `solicitar-recuperacion.usecase.ts` | Crea también el código (`recuperacion_codigo`, 10 min) y lo pasa al correo |
| `ports/email-sender.port.ts`, `mail/nodemailer-email.service.ts` | Parámetro opcional `codigo`; el correo lo muestra debajo del botón |
| `dto/recuperar-password.dto.ts` | `RestablecerConCodigoDto` |
| `use-cases/restablecer-con-codigo.usecase.ts` (nuevo) + spec | Comprueba código, vencimiento e intentos; cambia la contraseña; anula código y enlace |
| `restablecer-password.usecase.ts` | Al usar el enlace anula también el código |
| `controllers/auth.controller.ts`, `usuarios.module.ts` | Ruta `POST auth/reset-password-codigo` |

Pruebas del backend: 15 de 15 en `src/identidad/usuarios` (6 nuevas).

### Verificación en vivo (2026-12-03, con consentimiento del usuario)

El usuario restableció la contraseña de su cuenta (id 6) desde el escritorio en modo API con el código del correo y
luego inició sesión con la nueva. Consulta de solo lectura: `usuarios.passwordActualizadoAt` = 09:49:23; en
`email_codes`, el código (`recuperacion_codigo`, 0 intentos fallidos) y el enlace (`recuperacion_password`) de la
misma solicitud quedaron con `usedAt` = 09:49:23, así que el enlace de la web ya no sirve.

## Cambios hechos en el backend (autorizados por el usuario el 2026-12-03, sin commit)

| Archivo | Cambio |
|---|---|
| `usuario.repository.ts`, `usuario-typeorm.repository.ts` | `buscarPorIdentificacion` (incluye borrados lógicos); `aOrm` guarda `emailVerifiedAt` (RG4, RG5) |
| `crear-usuario.usecase.ts` | 409 «Ya existe un usuario con esa identificación» (RG4) |
| `verificacion-correo.service.ts` | Misma comprobación al actualizar un registro pendiente; al verificar, `estado` = `activo` para el Aprendiz y `por_aprobar` para el Encargado técnico (RG3, cambio del 2026-12-04) |
| `login.usecase.ts` | 401 «Tu cuenta está pendiente de aprobación…» para `por_aprobar` (RG3) |
| Pruebas | `crear-usuario.usecase.spec.ts`, `verificacion-correo.service.spec.ts` (nuevas) y un caso en `login.usecase.spec.ts`: 9 de 9 correctas |

`estado` es `varchar`: el valor `por_aprobar` no cambia el esquema. Los guards (`RolesGuard`, `AdminGuard`, permisos) ya
exigen `estado = activo`, así que una cuenta por aprobar no accede a nada. La web muestra el mensaje del servidor tal cual.

## Verificación en vivo de la aprobación (RG3 y RG5, 2026-12-03, con consentimiento del usuario)

Cuenta nueva id 7 registrada desde el escritorio en modo API. Tras verificar el correo quedó `por_aprobar` y el login
respondió «Tu cuenta está pendiente de aprobación…»; el administrador la activó en Usuarios («Activar») y la cuenta
inició sesión. Consulta de solo lectura: `estado` = `activo`, `emailVerifiedAt` = 09:59:24 (RG5 corregido),
`lastLoginAt` = 10:02:34.

Observación: el primer intento de «Crear cuenta» superó los 15 s de espera del escritorio porque el servidor envía el
correo antes de responder (la cuenta sí se creó como `pendiente`); al repetirlo respondió a tiempo. Repetir es seguro:
el backend reutiliza la cuenta pendiente y envía un código nuevo (solo vale el último).
