# Producción: cosechas (lotes de producción)

Servicio del escritorio: `ApiCosechasService`. Backend: `produccion/lote-produccion` (`/lotes-produccion`) y
`catalogos/productos_agro` (`/productos_agro`).

## Contrato

| Acción | Ruta | Notas |
|---|---|---|
| Listar | `GET /lotes-produccion` | Cada cosecha es un lote con `cantidadKg`, `stockDisponibleKg`, `costoTotal`, `unidadMedida` |
| Registrar | `POST /lotes-produccion` | El servidor calcula el costo (lo acumulado por el cultivo sin repartir) y registra el movimiento de entrada |
| Editar | `PATCH /lotes-produccion/:id` | Cambiar la cantidad corrige el stock sin bajar de lo vendido |
| Eliminar | `DELETE /lotes-produccion/:id` | Permiso `produccion.eliminar` |

## Unidad de la cosecha (PR1, resuelto el 2026-12-03)

Cambio en el backend autorizado por el usuario el 2026-12-03 (columna nueva `lotes_produccion.unidad_medida`, vacía = kg).

| Unidad en el formulario | Se envía | Se muestra |
|---|---|---|
| kg | `cantidadKg` = cantidad, `unidadMedida` = `kg` | kg |
| toneladas | `cantidadKg` = cantidad × 1000, `unidadMedida` = `toneladas` | toneladas (kg ÷ 1000) |
| unidades, cajas | `cantidadKg` = la misma cantidad, sin convertir; `unidadMedida` = `unidades`/`cajas` | unidades o cajas |

- Las cosechas registradas antes del cambio no tienen unidad y se leen como kg.
- **La web no conoce la columna:** una cosecha de 45 cajas aparece allí como «45 kg». El usuario lo aceptó.
- En Ventas del escritorio solo se venden por kg las cosechas medidas en kg (regla del prototipo,
  `ModelosVentas.KgDisponibles`). Las de toneladas, unidades o cajas no aparecen para vender.

## Pendientes

| # | Funcionalidad de Figma | Por qué no se guarda | Cambio necesario |
|---|---|---|---|
| PR2 | Cambiar el producto de una cosecha ya registrada | `PATCH /lotes-produccion/:id` no actualiza `productoAgroId` | Permitirlo en el caso de uso de actualizar. Mientras tanto el nombre se conserva en memoria |
