# Reporte nocturno FiscaBT

Fecha UTC: 2026-12-16 03:10
Commit base: e015361 Deploy Prod Final: fix Sum + UX grid + Todo OK

## Estado de Prod (solo lectura)

- /health: 200. Staging /health: 200.
- HTML de Prod trae `probarTodoCuadro`, `mainMenu` (grid) y `app.js?v=4`.
- app.js trae "Todo OK" y "Resultado de pruebas"; styles trae grid movil.
- Base `prod-verify3.db`: 118,784 bytes, HTTP 200 por Kudu, sin cambios de
  tamano tras el deploy. No corrupta. `ADMIN_PASSWORD` sin tocar.
- Logs Azure Prod (archivos 2026-12-15 y 2026-12-16): tras el arranque
  2026-12-16T02:56:35 UTC hay 0 excepciones y 0 `fail:`.
- Unica excepcion en la ventana: 2026-12-15T19:33:21 UTC, endpoint Dashboard
  (Antifraude/Reportes), `SQLite cannot apply aggregate operator 'Sum'`.
  Es anterior al deploy y ya quedo corregida con el fix Sum. No hay
  excepciones nuevas que reportar.

## Estado de tests

- Build: 0 errores. Tests: 44/44 en verde.

## Staging vs Prod

- app.js identico byte a byte (54,318 caracteres) en Staging y Prod.
- styles.css identico (12,213) e index.html identico. Mismo commit desplegado.
- Ambos traen "Todo OK". Estan iguales.

## Exportaciones en Staging (sin login)

- Rutas reales: `/api/Exportaciones/reporte-mensual-excel`,
  `/api/Exportaciones/reporte-mensual-pdf`, `/api/Exportaciones/facturas-excel`.
- Sin token responden 401 (correcto, piden sesion), no 500.
- El 200 con descarga ya lo probo el usuario desde la UI; sin password no se
  puede repetir de noche sin leer secretos.

## Seguridad rapida

- `/api/Admin/backup-db`, `/api/Admin/auditoria`, `/api/Admin/usuarios` sin
  token: 401 en Staging. Ni 200 ni 500.
- HTML y app.js de Prod no contienen `ADMIN_PASSWORD` ni `Jwt__Secret`.
- Sin `Console.WriteLine` en la API. Sin contrasenas duras salvo el fallback
  de desarrollo `Admin123!` en Program.cs, que solo aplica en Development
  (fuera de Development el seed falla sin `ADMIN_PASSWORD` en entorno).
- Nota menor: el placeholder del login muestra un password de ejemplo de
  desarrollo. Quitarlo manana y redesplegar.

## TODOs encontrados

- TODO/FIXME reales: 0. Las coincidencias eran la palabra "Metodo".

## Limpieza

- Borrado: `prod-final.zip` y la carpeta vieja `publish/` (fuera de git).
- Conservado: `prod-backup-2026-12-16.db` (respaldo, fuera de git).
- `git ls-files`: sin .zip, .db, .log, bin/ ni obj/ trackeados.
- `.gitignore` ahora incluye `*.db`, `*.log`, `publish-*/`,
  `appsettings.Local.json`, `appsettings.Production.json`, `prod-backup-*.db`.

## Sugerencias para manana (prioridad)

1. Login en Prod, Probar todo, y confirmar "Todo OK - 19 paginas" en pantalla.
2. Quitar el placeholder de password del login y probar Excel/PDF con sesion.
3. Primer cliente real en Prod y luego dominio propio.
