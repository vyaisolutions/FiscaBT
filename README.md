# FiscaBT — V1 Demo Seguro

FiscaBT es un sistema web de demostración para gestionar clientes, emitir facturas,
calcular comisiones, evaluar riesgo antifraude, conciliar archivos externos y ver
reportes en un dashboard. Es una **V1 Demo Seguro**: sirve para validar el flujo
completo sin operar dinero real.

## Arquitectura

| Capa | Tecnología |
|---|---|
| API | .NET 8 / C# con ASP.NET Core |
| Datos | Entity Framework Core + SQL Server |
| Auth | JWT en cookie HttpOnly, roles Usuario y Admin |
| Frontend | HTML + CSS + JavaScript sin frameworks, en `src/FiscaBT.Api/wwwroot/` |
| Tests | xUnit en `src/FiscaBT.Tests/` |

Límites explícitos de esta V1:

- Sin PAN real: nunca se captura, procesa ni guarda número de tarjeta.
- Sin ISO 8583 en vivo: no hay mensajería financiera conectada.
- Sin PROSA live ni ningún procesador de pagos real: comisiones, antifraude y
  conciliación son motores internos de demo sobre datos propios.

Flujo general: el usuario entra con su cuenta, la API emite la cookie de sesión,
y desde el frontend puede operar clientes, facturas, comisiones, antifraude,
conciliación y reportes. Los borrados y acciones Admin se validan siempre en el
servidor con `[Authorize(Roles = "Admin")]`.

## Fases

### Fase 0.5 — Hardening Auth

- Token JWT en cookie `fisca_auth`: HttpOnly, SameSite=Lax, Secure. El frontend ya
  no guarda el token en localStorage.
- Rate limit en `POST /api/Auth/login`: 5 intentos fallidos bloquean la cuenta/IP
  durante 15 minutos, con respuesta `429`.
- Password policy al registrar: mínimo 8 caracteres, una mayúscula, un número y
  bloqueo de 20 contraseñas comunes o filtradas (`123456`, `Admin123!`, `password`, etc.).
- `POST /api/Auth/logout` invalida el token en el servidor, porque guarda su JTI
  como revocado, y borra la cookie.
- Secretos solo por variables de entorno. Nada hardcodeado en `appsettings.json`.
- Tabla `Auditoria`: quién hizo qué y cuándo en login, logout, register, make-admin,
  antifraude y conciliación.

### Fase 1 — Motor de Facturas

Clientes y facturas con IVA calculado en el servidor:
`Iva = Subtotal * 0.16` y `Total = Subtotal + Iva`, con redondeo comercial a 2 decimales.

Ejemplo real: subtotal $1,000.00, IVA $160.00, **total $1,160.00**.

Endpoints principales: `GET/POST /api/Clientes`, `GET/PUT/DELETE /api/Clientes/{id}`,
`GET/POST /api/Facturas`, `GET/PUT/DELETE /api/Facturas/{id}` y
`GET /api/Facturas/por-cliente/{clienteId}`. El DELETE es solo Admin.

### Fase 2 — Motor de Comisiones

Sobre el total de la factura aplica MDR 3.5%, IVA 16% sobre la comisión y neto al comercio:

- `POST /api/Comisiones/calcular` con `{ "facturaId": 1 }`
- `GET /api/Comisiones/por-factura/{id}`

Ejemplo real ya verificado en el demo:

| Concepto | Cálculo | Monto |
|---|---|---|
| Total factura | 1000 × 1.16 | $1,160.00 |
| Comisión MDR 3.5% | 1160 × 0.035 | $40.60 |
| IVA comisión | 40.60 × 0.16 | $6.50 |
| Neto al comercio | 1160 − 40.60 − 6.50 | **$1,112.90** |

En el frontend, el detalle de cada factura muestra esta comisión en `#comisionDetalle`.
Si la factura aún no tiene comisión, muestra el botón **Calcular Comisión**.

### Fase 3 — Reportes

- `GET /api/Reportes/resumen`
- `GET /api/Reportes/total-por-cliente`, ordenado por facturado descendente
- `GET /api/Reportes/total-por-mes?anio=2026`, y sin `anio` usa el año actual

Las agrupaciones se hacen con EF Core y `GroupBy` en el servidor.

### Fase 4 — Motor Antifraude

Evalúa una factura ya creada y guarda score, reglas disparadas, decisión y fecha en
la tabla `Antifraude`, además de registrar el evento en `Auditoria`.

- `POST /api/Antifraude/evaluar` con `{ "facturaId": 1 }`
- `GET /api/Antifraude/por-factura/{id}`

| Regla | Condición | Puntos |
|---|---|---|
| Monto alto | Total > 50000 | +40 |
| Cliente nuevo | Creado hace menos de 7 días | +20 |
| Velocidad | Más de 3 facturas del cliente en 1 hora | +30 |
| Folio duplicado | Mismo folio y mismo cliente | +50 y bloquea |
| Monto redondo sospechoso | Total exacto 10000, 50000 o 100000 | +10 |

Decisión: score >= 70 es `RECHAZADA`, de 40 a 69 es `REVISION` y menor a 40 es `APROBADA`.
Un folio duplicado bloquea la factura y su decisión es `RECHAZADA`.

Ejemplo real ya verificado: la factura F-002 dio **score 20 por Cliente nuevo** y
decisión **APROBADA**. En el frontend, el detalle muestra la caja Antifraude en verde,
amarillo o rojo según la decisión, con botón **Evaluar Antifraude** si aún no existe.

### Fase 5 — Conciliación

Compara un CSV externo contra las facturas del sistema y guarda cada resultado con
estado, diferencia y fecha en la tabla `Conciliacion`. Cada subida reemplaza el
reporte anterior y queda registrada en `Auditoria`.

- `POST /api/Conciliacion/subir-archivo` con el CSV en `multipart/form-data`
- `GET /api/Conciliacion/reporte`

```csv
folio,total,fecha,referencia
F-002,1160.00,2026-12-15,REF123
```

| Estado | Significado |
|---|---|
| `CONCILIADA` | Existe y el total coincide, con diferencia hasta 0.01 por redondeo |
| `DIFERENCIA MONTO` | Existe, pero el total difiere en más de 0.01 y se guarda la diferencia |
| `FALTANTE EN SISTEMA` | Viene en el CSV, pero no hay factura con ese folio |
| `FALTANTE EN ARCHIVO` | Hay factura en el sistema, pero no viene en el CSV |

Ejemplo real ya verificado: **F-002 quedó `CONCILIADA`** con sistema 1160.00 y
archivo 1160.00. En el frontend, la sección **Conciliación** permite subir el CSV y
muestra la tabla en verde, rojo o amarillo según el estado.

### Fase 6 — Dashboard + Reportes PRO

En la parte superior del frontend hay un Dashboard con filtro por mes y 4 tarjetas:
Total Facturado, Total Comisiones, Total Neto y Total Antifraude Rechazadas.
Abajo muestra el Top 5 de clientes por facturado y las últimas 5 conciliaciones.

Se alimenta de `GET /api/Reportes/dashboard?anio=2026&mes=12`, que agrega en el
servidor los datos de facturas, comisiones y antifraude sin tocar esos motores, y de
`GET /api/Conciliacion/reporte`. Sin filtro de mes muestra todos los datos.

Ejemplo real ya verificado: facturado **$1,160.00**, comisiones **$40.60** y
neto **$1,112.90**.

## Cómo correrlo

Define los secretos como variables de entorno (PowerShell):

```powershell
$env:ConnectionStrings__Default = "Server=localhost,1433;Database=FiscaBT;User Id=sa;Password=TU_PASSWORD;TrustServerCertificate=True"
$env:Jwt__Key = "TU_SECRETO_DE_AL_MENOS_32_CARACTERES"
dotnet run --project src\FiscaBT.Api --launch-profile http
```

- Frontend: http://localhost:5111/
- Swagger: http://localhost:5111/swagger

Usuario demo sembrado solo si no hay usuarios: `admin@test.com` / `Admin123!` con
rol Admin. Esa contraseña es solo del seed demo y no se acepta al registrar cuentas nuevas.

Para subir a staging, sigue los pasos de [DEPLOY.md](DEPLOY.md).

## Tests

```powershell
dotnet test
```

Resultado actual: **87 de 87 tests en verde**. Cubren MDR 0.035, IVA 16% de facturas
e IVA de comisión, redondeo a 2 decimales, password policy, bloqueo de login tras
5 intentos, cada regla antifraude con sus 3 umbrales, conciliación exacta, con
diferencia, faltantes y redondeo de 0.01, los totales del Dashboard con filtro
por mes y Top 5, expiración de sesión y 403 de Solo Ver (Fase 11), folio duplicado
y adjuntos (Fase 12), sobrepago bloqueado y cobro por mes (Fase 13), respaldos y
retención de 7 (Fase 14), y paginación, validaciones y filtro por empresa (Fase 15).

Verificación de cierre de la V1: `dotnet build` con 0 errores y 0 warnings, y la API
respondiendo en http://localhost:5111/ con los secretos cargados solo por entorno.

## Estado actual — Fases 1-10 al 100%

| Fase | Contenido | Tests |
|---|---|---|
| 1-3 | Auth JWT, Facturas, Reportes, frontend SPA | ✅ |
| 4 Antifraude | Score, umbrales 40/70 | ✅ |
| 5 Conciliación | CSV, 4 estados | ✅ |
| 6 Dashboard | Tarjetas, gráficas, top 5 | ✅ |
| 7-8 Deploy + UX | Staging/Prod, menú grid, cuadro Probar todo | ✅ |
| 9 Filtros + recordatorios | Filtros AND, urgentes top 5, badges, persistencia | ✅ |
| 10 Limpieza | Endpoint exacto F-004/F-005, ADMIN_PASSWORD por entorno | ✅ |

Resultado actual: **61 de 61 tests en verde** (`dotnet test FiscaBT.sln`).

## Estado actual — Fases 11-15

| Fase | Contenido | Tests | Evidencia |
|---|---|---|---|
| 11 Seguridad Pro | Sesión 8h con "expira en", lockout 15 min, página /Auditoría con IP, rol Solo Ver (403 en servidor) | bloqueo tras 5 fallos, 403 Solo Ver, auditoría | `GET /api/Auth/sesion`, `POST /api/Auth/login` 429 |
| 12 Facturas reales | PDF con logo, folio automático `siguiente-folio`, PUT recalcula IVA/total/comisiones, adjuntos .xml/.pdf 5MB en /uploads | folio duplicado, adjuntos | `GET siguiente-folio`, buscador global |
| 13 Dinero real | Abonos parciales con barra y badge, sin sobrepago; botón WhatsApp; Excel/PDF con cobrado/pendiente y gráficas; Facturado vs Cobrado en canvas | sobrepago 400, Parcial→Pagada | `GET /api/Facturas/{id}/abonos` |
| 14 Respaldo auto | Job 2 AM (`RespaldoNocturnoService`), página /Respaldos solo Admin, retener 7, restaurar con doble confirmación RESTAURAR + auto-respaldo previo | .db válido, retención 7, path traversal | `GET/POST /api/Admin/respaldos` |
| 15 Multi/escala | Tabla Empresas (seed FiscaBT), EmpresaId en clientes/facturas/gastos + selector, validación nombre/subtotal/pago, paginación 20/pág. con total y TotalMonto | paginación, validaciones, empresa | `GET /api/Clientes?page=2`, `GET /api/Facturas?page=1` |

Resultado actual: **87 de 87 tests en verde** (`dotnet test FiscaBT.sln`).

Variables nuevas en Azure App Settings: `SOLO_VER_PASSWORD` (password del usuario Solo Ver; sin valor default, solo se crea si existe). Todo lo demás sigue por entorno (`ConnectionString__FiscaDb`, `Jwt__Secret`, `ADMIN_PASSWORD`).

## Estado actual — Fases 16-20

| Fase | Contenido | Tests |
|---|---|---|
| 16 UX móvil | Menú inferior 5 iconos + Más, FAB "+", facturas en tarjeta en celular, botones 44px+ | HTML/CSS/JS contienen marcadores responsive |
| 17 Notificaciones | Página /Configuración (SMTP por variables), recordatorio correo a 3 días sin duplicar, campana → urgentes, log en Auditoría | no duplica, no envía si Pagada, canal App sin SMTP |
| 18 Contabilidad | Página /Contabilidad con mes/año, IVA cobrado/por cobrar, Excel 3 hojas, categorías fijas, cierre/reapertura de mes que bloquea edición | cierre bloquea PUT/DELETE, Excel 3 hojas, categoría inválida |
| 19 Portal cliente | Link /c/[token] solo sus facturas, copiar/regenerar link, PDF por factura, 404 genérico | token A no ve B, token inválido 404 |
| 20 Endurecimiento | Rate limit 100/min/IP en /api/* (429), headers de seguridad, rechazo de HTML, página /Estado del sistema | rate limit, Higiene, 400 con script |

Resultado actual: **110 de 110 tests en verde** (`dotnet test FiscaBT.sln`).

Variables nuevas en Azure App Settings (solo nombres, sin valores): `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM`, `WHATSAPP_NUMERO`.

## Estado actual — Fases 21-25

| Fase | Contenido |
|---|---|
| 21 Link de cobro | `/pagar/[token]` 7 días, pago parcial/total sin sobrepago, alerta PAGO_LINK en campana |
| 22 Firma y sello | Logo/firma PNG en Configuración, PDF con sello PAGADA/PENDIENTE y QR a `/verificar/[folio]-[fiscal]` |
| 23 Resumen IA local | Reglas sin API externa, card en Dashboard, PDF descargable |
| 24 Permisos y equipo | Rol Cobranza (pagos/recordatorios, sin borrados ni config), página Equipo, desactivar mata sesión |
| 25 PWA + rendimiento | manifest + service worker + Instalar app, índices DB, ZIP con db+PDFs+Excel, limpieza |

Resultado actual: **142 de 142 tests en verde** (`dotnet test FiscaBT.sln`).

Variables nuevas en Azure App Settings (solo nombres, sin valores): `CUENTA_CLABE`, `CUENTA_NUMERO`, `BANCO_NOMBRE` (datos de transferencia del link de cobro).

## Estado actual — Fases 26-30

| Fase | Contenido |
|---|---|
| 26 Pagos prueba | `POST /api/Pagar/[token]/pagar-tarjeta` solo en `MODO_PAGO=prueba`, crea abono "Tarjeta (prueba)", live bloqueado, auditoría `PAGO_TARJETA_SIMULADO`. Sin keys no rompe. Nunca cobra real |
| 27 SAT sin timbrar | Cliente: régimen fiscal, uso CFDI, código postal validados. Factura: PUE/PPD, forma 01/03/04, uso heredado. `GET /api/Exportaciones/factura/[id]/xml-contador` CFDI 4.0 con leyenda NO TIMBRADO |
| 28 Idioma y moneda | Selector ES/EN + MXN/USD en header, preferencia guardada, menú y paneles traducidos, símbolo y formato de fecha por idioma. Solo muestra, no convierte |
| 29 Alertas avanzadas | Solo Admin: vencidas >30 días, deudores >$10k, gastos +50%, sin abono 15 días. Top 5 deudores + Top 5 gastos. Job 2 AM genera resumen, Exportar Alertas PDF |
| 30 Cierre final | Sin console.logs ni TODOs. [MANUAL_USUARIO.md](MANUAL_USUARIO.md), [MANUAL_CONTADOR.md](MANUAL_CONTADOR.md), página /ayuda.html con buscador, /Estado con versión, commit, totales y botón Verificar todo |

Resultado actual: **166 casos** (138 Fact + 6 Theory con 28 InlineData), compilan con 0 errores; CI corre `dotnet test` en cada push a `main`.

Variables nuevas en Azure App Settings (solo nombres, sin valores): `STRIPE_PUBLIC_KEY`, `STRIPE_SECRET_KEY`, `MERCADO_PAGO_TOKEN`, `MODO_PAGO` (prueba por default; live siempre bloqueado).

## Arquitectura final

- API ASP.NET Core (.NET 8) + EF Core + SQLite (un archivo .db por slot). Sin SQL Server en Azure.
- Auth: JWT en cookie HttpOnly + roles Admin / Cobranza / Operador / Solo Ver. Filtro global SoloVerFiltro (403) + rate limit 100/min/IP (429) + headers de seguridad.
- Frontend: HTML/CSS/JS sin frameworks en `wwwroot/`, PWA básica (manifest + service worker solo lectura offline).
- Portales públicos sin login: `/c/[token]` (cliente), `/pagar/[token]` (7 días), `/verificar/[folio]-[fiscal]`.
- Trabajos nocturnos: respaldo 2 AM (retención 7) y recordatorios 8 AM (sin duplicar).
- Desplegar: push a `main` -> GitHub Actions (Staging y Prod). Antes de deploy a Prod: descargar respaldo manual (paso obligatorio, el workflow no tiene credenciales).

## Operación

- **Desplegar:** push a `main` -> GitHub Actions despliega Staging y Prod solos.
- **Antes de deploy a Prod:** descargar respaldo (Admin > Dashboard > Descargar respaldo), el workflow no tiene credenciales para hacerlo solo, queda registrado aquí como paso manual obligatorio.
- **ADMIN_PASSWORD:** solo vive en Azure App Settings (Portal > App Service > Configuration). Nunca en código ni commits.
- **Respaldo Prod:** entrar como Admin > Dashboard > Descargar respaldo, verificar ~100+ KB.
- **Limpieza test:** `/swagger` > `POST /api/Admin/limpiar-f004-f005` con sesión Admin (solo esos folios).
- **Tests:** `dotnet build FiscaBT.sln` (0 errores) y `dotnet test FiscaBT.sln` (verdes).

## V2 Producción — Pendiente

Esto **no** está implementado en la V1 y requiere diseño, certificación y acuerdos
con terceros antes de escribir código:

- ISO 8583 en vivo contra un switch o procesador autorizado.
- Integración con EGLOBAL o el adquirente que corresponda.
- SPEI para dispersión y liquidación al comercio.
- PCI DSS: alcance, tokenización, bóveda de llaves, auditoría y evidencia de cumplimiento.
- Endurecimiento extra: HTTPS obligatorio con certificado válido, secretos en un
  gestor dedicado, respaldos, monitoreo y plan de respuesta a incidentes.
