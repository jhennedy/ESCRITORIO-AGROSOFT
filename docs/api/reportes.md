# Reportes — contrato con la API

Servicio: `ApiReportesService` (`src/Agrosoft.Infrastructure/Reports/ApiReportesService.cs`).
Conectado el 2026-12-03, sin cambios en el backend ni en la base de datos.

El backend no tiene un endpoint de reportes; el permiso `reportes.ver` existe, pero no hay un controlador. Por eso el escritorio calcula los tres reportes con los servicios que ya están conectados:

| Dato | Servicio | Endpoint |
|---|---|---|
| Unidades productivas (filtro) y lotes (área) | `ITerritorioService` | `/unidades-productivas`, `/lotes` |
| Ventas | `IVentasService` | `/ventas` |
| Cosechas | `ICosechasService` | `/lotes-produccion` |
| Insumos y su kardex | `IInventarioService`, `IMovimientosInventarioService` | `/insumos`, `/movimientos-insumos` |

## Rendimiento de ventas
- Entran las ventas con fecha dentro del periodo y que no estén anuladas. Si se elige una unidad, solo las de esa unidad.
- Se agrupan por cultivo de la línea y por unidad productiva.
- Ingresos = cantidad × precio por kg de cada línea, sin descuentos ni impuestos.
- Costo = cantidad × costo por kg del lote de producción.
- Utilidad = ingresos − costo. Margen = utilidad ÷ ingresos.

## Rendimiento de producción
- Entran las cosechas con fecha dentro del periodo y de la unidad elegida. Se agrupan por cultivo y lote.
- Las toneladas se pasan a kg (× 1000). Las cosechas en cajas o unidades se muestran en su unidad y no suman a los kg.
- Kg/ha usa el área del lote registrada en Territorio.
- Kg/planta se muestra como «—», porque los cultivos no registran el número de plantas.

## Inventario de insumos
- Entran los insumos que no están inactivos ni dados de baja. Las herramientas y los activos no entran.
- El inventario no pertenece a una unidad productiva, así que el filtro de unidad no lo cambia.
- Stock y valor son los actuales. Entradas y salidas son las del kardex dentro del periodo, en unidad de uso.
- El estado compara el disponible (stock − reservado) con el mínimo:
  - Agotado si el disponible es 0 o menos.
  - Stock bajo si el disponible es menor o igual al mínimo.
  - Normal en otro caso.

## Pendientes
- **RE1.** La descarga del PDF sigue simulada: muestra la vista previa, pero no escribe ningún archivo.
- **RE2.** Las fechas iniciales son las de Figma (01/10/2026 – 08/11/2026). Con datos reales de otro mes, la pantalla muestra «sin datos» hasta que se cambian las fechas.
- **RE3.** Un endpoint de reportes en el backend evitaría descargar todas las ventas, cosechas y kardex en cada consulta. Hoy no hace falta: los volúmenes son pequeños.
