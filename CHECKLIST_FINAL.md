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
