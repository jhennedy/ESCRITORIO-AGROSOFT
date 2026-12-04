# Wiki — contrato con la API

Servicio: `ApiWikiService` (`src/Agrosoft.Infrastructure/Wiki/ApiWikiService.cs`).
La Wiki muestra dos fuentes en una sola lista: primero los artículos propios y luego las fichas de AgroVisión.

## Artículos propios (fichas EPA)

| Acción | Endpoint | Permiso |
|---|---|---|
| Listar | `GET /epas` | `wiki.ver` |
| Crear | `POST /epas` | `wiki.crear` |
| Editar | `PATCH /epas/:id` | `wiki.editar` |
| Eliminar | `DELETE /epas/:id` | `wiki.eliminar` |

Cómo se muestra cada campo de la ficha:

| En la Wiki | En la ficha EPA |
|---|---|
| Título | `nombre` |
| Categoría | `tipoEpa` (plaga → Plagas, enfermedad → Enfermedades) |
| Resumen | `descripcion` |
| Contenido | `manejoYControl` (o `sintomas` si la ficha solo tiene eso) |
| Cultivo | el primer tipo de cultivo de la ficha («General» si no tiene) |
| Autor | `creadoPor` |
| Fecha | `createdAt` |

Pendientes:
- **WI1.** El backend no guarda «Publicado/Borrador». Ese estado solo dura mientras la app está abierta.
- **WI2.** El backend no cuenta lecturas, así que se muestran en 0.

## Catálogo de AgroVisión (solo lectura, 2026-12-03)

AgroVisión es un proyecto del SENA (CGDSS, Pitalito). Su API pública está documentada en https://agrovision.sbs/docs:

- Base: `https://agrovision.sbs/api/public/v1`.
- Endpoints: `GET /catalog?tipo=&q=` y `GET /catalog/{id|clave}`.
- No pide autenticación y permite 300 peticiones por minuto.
- La página https://agrovision.sbs/descargas solo descarga la app móvil CoffeeCheck.

El escritorio no llama directamente a agrovision.sbs. Pasa por el puente del backend, que ya existía:

| Endpoint del backend | Permiso | Llama a |
|---|---|---|
| `GET /agrovision/catalogo?tipo=&q=` | `wiki.ver` | `/catalog` |
| `GET /agrovision/catalogo/:id` | `wiki.ver` | `/catalog/:id` |

Cómo se muestra cada ficha (en diciembre de 2026 son 17, todas del café):

| En la Wiki | En la ficha de AgroVisión |
|---|---|
| Id | `av-` + `id` (así el escritorio la reconoce) |
| Título | `nombreComun` |
| Categoría | `tipo`: enfermedad → Enfermedades, plaga → Plagas, deficiencia → Fertilización, sano → Cultivos |
| Cultivo | `cultivo` (cafe → Café) |
| Resumen | `descripcion` |
| Contenido | secciones `##` con síntomas, partes afectadas, hospederos, medidas de contención, protocolo químico, nombre científico y sinónimos, más la fuente y si la avaló un agrónomo |
| Autor | «AgroVisión · SENA» |
| Fecha | «—» (la ficha no trae fecha) |
| Foto | `fotoUrl` |

Reglas:
- **Solo lectura.** Las fichas de AgroVisión no muestran Editar ni Eliminar. El servicio rechaza guardarlas o eliminarlas sin llamar a la API.
- **Si AgroVisión no responde** (el backend devuelve 502), la Wiki muestra solo los artículos propios y no muestra ningún error.
- **Foto (`fotoUrl`, solo https).** Se ve como miniatura en la lista, en lugar del icono, y en grande en el detalle, debajo de la cabecera. WPF la descarga en segundo plano con `ImagenWebConverter`.
- **«Ver detalle».** Por pedido del usuario (2026-12-03), el botón «W Wikipedia» de Figma se cambió por «Ver detalle», que abre la ficha (igual que hacer clic en el título). Esto vale para todos los artículos, no solo los de AgroVisión.

## Vista de lista o de iconos (2026-12-03)

A pedido del usuario, la Wiki tiene dos botones junto a la búsqueda, «Lista» e «Iconos»:
- **Lista** es la tabla de Figma.
- **Iconos** muestra tarjetas de 3 por fila. Cada tarjeta solo tiene la foto grande (o, si no hay foto, el icono de la categoría con su color), el nombre y el botón «Ver detalle». Editar y Eliminar se hacen desde la lista o desde el detalle.

La vista elegida se recuerda mientras la app esté abierta. No se guarda en la base de datos ni en el backend.
