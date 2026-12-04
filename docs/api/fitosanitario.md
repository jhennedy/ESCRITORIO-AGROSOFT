# Contrato API: Control fitosanitario

Servicio del escritorio: `IFitosanitarioService`.
- Modo simulado: `DemoFitosanitarioService`.
- Modo API: **`ApiFitosanitarioService`**.

Backend inspeccionado en solo lectura: `Agrosoft_Backend/src/produccion/control_fitosanitario`. **No se modificó el
backend ni el esquema.**

## Regla de diseño

En modo API las pantallas son las mismas que en Figma: Contingencias, Tratamientos y Aprobaciones, con sus mismos
modales, textos y avisos. Lo que cambia son los datos, que vienen del servidor:
- Las contingencias y los tratamientos.
- Las listas de los formularios:
  - EPA: `GET /epas`.
  - Responsables: usuarios activos.
  - Origen del tratamiento: contingencias del cultivo, más «Aplicación preventiva».

## Endpoints usados

| Operación del escritorio | Método y ruta | Permiso |
|---|---|---|
| Lista de contingencias | `GET /contingencias` | `fitosanitario.ver` |
| Registrar contingencia (cultivo, EPA, fotografías en base64; máximo 6 de 450 KB) | `POST /contingencias` | `fitosanitario.crear` |
| Editar o cambiar el estado de una contingencia | `PATCH /contingencias/:id` | `fitosanitario.editar` |
| Eliminar contingencia (borrado lógico) | `DELETE /contingencias/:id` | `fitosanitario.eliminar` |
| Lista de tratamientos | `GET /tratamientos-fitosanitarios` | `fitosanitario.ver` |
| Registrar tratamiento (el del administrador nace aprobado; el del técnico, pendiente) | `POST /tratamientos-fitosanitarios` | `fitosanitario.crear` |
| Corregir un tratamiento rechazado (vuelve a quedar pendiente) o cambiar el estado de uno aprobado | `PATCH /tratamientos-fitosanitarios/:id` | `fitosanitario.editar` |
| Aprobar o rechazar con observaciones | `POST /tratamientos-fitosanitarios/:id/aprobacion` | `fitosanitario.aprobar` (solo administrador) |
| Listas del formulario | `GET /epas` (`wiki.ver`; sin permiso queda vacía), `GET /usuarios` | — |

Las notificaciones las crea el backend: una contingencia nueva avisa a los administradores, y un tratamiento del
técnico también. La decisión sobre un tratamiento le llega a quien lo registró.

## Pendientes del backend

| # | Funcionalidad de Figma | Por qué no se guarda | Cambio necesario |
|---|---|---|---|
| FI1 | Cambiar el «Responsable» al editar una contingencia | La tabla `contingencias` solo guarda quién la registró | Columna o campo `responsable` (cambia el esquema) |
| FI2 | Cambiar la «Unidad» al editar una contingencia fuera de un cultivo | Solo se puede cambiar con lote o cultivo, que el formulario de Figma no pide | Ninguno mientras el módulo se use dentro de un cultivo, como en Figma |

Mientras tanto, FI1 se conserva en memoria mientras la aplicación está abierta.

## Pruebas

`tests/Agrosoft.Infrastructure.Tests/Phytosanitary/ApiFitosanitarioServiceTests.cs` cubre:
- Los mapeos.
- El registro con EPA y fotografías.
- La edición con FI1 en memoria y el borrado.
- La aprobación y el estado de un tratamiento aprobado.
- La corrección de uno rechazado.
- Las listas del servidor, y qué pasa sin permiso para la wiki.
