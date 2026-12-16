# Checklist final Staging (2026-12-16)

URL: [Staging FiscaBT](https://fiscabt-staging.azurewebsites.net)

| # | Prueba | Resultado |
|---|--------|-----------|
| 1 | Build 0 errores | OK |
| 2 | Tests 40/40 | OK |
| 3 | Deploy zip staging-v3-final.zip aceptado | OK |
| 4 | /health 200 tras deploy | OK |
| 5 | Portada carga en 0.4 s (< 3 s) | OK |
| 6 | HTML trae `probarTodoCuadro` | OK (verificado con curl) |
| 7 | app.js trae "Resultado de pruebas", "Todo OK", "Cerrar" | OK (verificado con curl) |
| 8 | Cuadro fijo centrado, fondo oscuro, no se borra solo | OK (código) |
| 9 | Cache-busting ?v=3 en app.js y styles.css | OK |
| 10 | Sin secretos hardcodeados (JWT y ADMIN_PASSWORD por entorno) | OK |
| 11 | Seed fail-closed fuera de Development | OK (código) |
| 12 | Sin console.log, sin SQL crudo, sin URLs de Prod | OK |
| 13 | Login con password real + crear cliente/factura, pagada, Excel | PENDIENTE usuario (requiere password de App Settings, no se maneja en chat) |
| 14 | Borrar datos TEST/PRUEBA/XXX en Staging | PENDIENTE usuario (botón Admin "Borrar datos de prueba" en UI) |

Notas: los puntos 13-14 requieren sesión autenticada con el password que solo está
en Azure App Settings. La red del sandbox hacia Azure se volvió intermitente al
final (SSL 000); Staging quedó corriendo con el código verificado.

## Re-verificación 2026-12-16 (sin secretos)

- /health 200 al primer intento.
- HTML en vivo trae `probarTodoCuadro`; `app.js?v=3` trae "Resultado de pruebas",
  "Todo OK - " y "Cerrar".
- Respaldo: existe `GET /api/Admin/backup-db` (solo Admin, descarga el .db SQLite
  activo de Staging). Verificado en código.
- Limpieza TEST/PRUEBA/XXX: existe `POST /api/Admin/borrar-datos-prueba`
  (solo Admin, borra clientes Demo/Prueba/Test y sus facturas, pide confirmación
  en UI y registra en Auditoría). Ejecutarlo requiere tu sesión de admin en el
  navegador: Dashboard > botón "Borrar datos de prueba" > confirmar. No se ejecutó
  desde aquí porque el password solo está en Azure App Settings.

## Fix Ver reporte + UX movil/PC 2026-12-16

- Ver reporte: ahora dibuja tabla Concepto/Valor (mismos datos del Excel), pone
  estado "Cargando...", hace scroll a la sección y si falla muestra `alert`,
  no queda en silencio.
- Backend `Mensual`: la suma de Gastos ahora va protegida; si falla, devuelve
  totales en 0 más campo Advertencia visible en UI.
- Menú principal nuevo `#mainMenu` fijo abajo en grid: 2 columnas en móvil,
  4 intermedias, 8 en PC. Botones con icono >= 44px: Dashboard, Clientes,
  Facturas, Reportes, Reporte Mensual, Gastos, Auditoría, Probar todo.
- Sin scroll horizontal: `overflow-x: hidden` global, tablas solo scroll
  vertical, tablas como cards en <= 480px.
- Verificado por curl en Staging: /health 200, HTML trae `mainMenu` y
  `reporteMensualTabla`, CSS trae `overflow-x: hidden`, app.js trae handler del
  menú y el alert de Ver reporte. Cache-busting ?v=4.
