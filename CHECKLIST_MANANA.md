# Checklist mañana FiscaBT (solo 3 clics, sin adivinar)

Staging: https://fiscabt-staging.azurewebsites.net
Prod: https://fiscabt-prod.azurewebsites.net

## PASO 1 - Respaldo de Prod (obligatorio antes de borrar)

1. Entra a Prod como Admin.
2. En el Dashboard pica **Descargar respaldo**.
3. Verifica que el archivo `.db` descargado pese ~100 KB o más.
4. Guárdalo con fecha, ejemplo: `respaldo-prod-2026-12-17.db`.
5. Si la descarga falla, DETENTE y no sigas al paso 3.

## PASO 2 - Cambiar ADMIN_PASSWORD (Portal, sin chats)

1. Abre Azure Portal > App Service **fiscabt-prod**.
2. Ve a **Configuration** > **Application settings**.
3. Edita el valor de `ADMIN_PASSWORD` con tu password nuevo.
4. Pica **Save** (la app se reinicia sola, tarda 1-2 min).
5. Entra a Prod con el password nuevo para confirmar.
6. NO escribas el password en ningún chat, commit ni correo.

## PASO 3 - Ejecutar limpieza (solo F-004, F-005, Donaldo)

1. En Prod abre `https://fiscabt-prod.azurewebsites.net/swagger`.
2. Busca `POST /api/Admin/limpiar-f004-f005` > **Try it out** > **Execute** (con tu sesión Admin).
3. Debe responder `facturasBorradas: 2`. Si responde 0, ya estaba limpio.
4. Solo borra esos 2 folios y al cliente si no le quedan otras facturas. Deja auditoría.

## PASO 4 - Verificar (pega esto en PowerShell después de limpiar)

```powershell
curl.exe -s -o NUL -w "health=%{http_code}`n" --max-time 45 https://fiscabt-prod.azurewebsites.net/health
```

Esperado: Facturas 0 en la tabla, Dashboard $0, `health=200`.
Si algo sale mal: NO reintentes borrar; restaura el `.db` del paso 1 y avisa.

## Probar Fases 11-15 en Staging (sin tocar Prod)

Staging: https://fiscabt-staging.azurewebsites.net (usuario admin@test.com).

1. Fase 11: entra como Admin, arriba debe decir "Sesión expira en Xh Ym". Abre Auditoría: hay filas de Login. Si existe `SOLO_VER_PASSWORD` en App Settings de Staging, entra como solo.ver@test.com: no ve botones de crear/borrar y borrar da 403.
2. Fase 12: crea una factura sin folio (usa Sugerir). En detalle, Descargar PDF abre PDF con logo. Edita monto: IVA/total se recalculan. Sube un .xml en adjuntos y descárgalo.
3. Fase 13: en detalle de factura registra un abono menor al total: badge PARCIAL con barra. Registra otro por el saldo: pasa a Pagada. Intenta pagar de más: error, no deja. Botón "Copiar WhatsApp" copia el texto. Reportes trae Excel/PDF con columnas cobrado/pendiente.
4. Fase 14: como Admin abre Respaldos, pica "Crear respaldo ahora", descarga el .db y verifica que abre. NO piques Restaurar en Staging con datos que quieras conservar (guarda respaldo previo primero, la página lo hace sola).
5. Fase 15: en Clientes/Facturas aparecen ◀ ▶ con "Página 1 de N". Cambia el selector de empresa arriba: los datos se filtran por empresa.

En Prod NO probar nada de esto todavía: Prod sigue limpio (Facturas 0, $0) hasta que se autorice.

## Verificación profunda Fases 11-15 (2026-12-17, automática)

Build 0 errores 0 warnings, tests 91/91 dos veces. Staging: health 200, limpiar/auditoria/respaldos/facturas/abonos/archivos 401 sin login, Actions Staging+Prod en verde. Bug encontrado y corregido: Solo Ver recibía 403 en logout y change-password (commit fix). PDF con nulos OK. Sesión 8h, lockout 429 y folio duplicado verificados en código + tests.

## Verificación profunda Fases 16-20 (2026-12-17, automática)

Build 0 errores 0 warnings, tests 110/110 dos veces. Staging: health 200, estado/conta/config 401 sin login, portal con token malo 404, /c/* sirve shell con mensaje genérico. Actions Staging+Prod en verde. Bug encontrado y corregido: rate limit estaba después de auth y nunca disparaba 429 (se movió antes de autenticación, commit fix). Menú móvil, FAB, cierre de mes, portal y duplicados verificados en código + tests.

## Probar Fases 21-25 en Staging (sin tocar Prod)

1. Fase 21: en detalle de factura pica "Generar link de cobro", abre el link en incógnito: ve folio, saldo y datos de transferencia. Registra un pago parcial y luego el resto. Intenta pagar de más: error.
2. Fase 22: como Admin sube logo y firma PNG en Configuración. Descarga el PDF de una factura: trae sello PAGADA/PENDIENTE y QR a /verificar. Abre el link /verificar en incógnito: solo nombre, RFC corto, monto, estado.
3. Fase 23: abre Resumen IA, genera el mes actual, verifica 3 recomendaciones y descarga el PDF. Revisa el card en Dashboard.
4. Fase 24: crea un usuario Cobranza en Equipo (password generado), verifica que no ve Configuración/Respaldos (403) y sí puede registrar abonos. Desactívalo y confirma que su sesión muere.
5. Fase 25: abre /manifest.json (200) y /sw.js (200). En Respaldos pica "Exportar todo en ZIP" y verifica que trae .db, pdfs/ y xlsx.

En Prod NO probar nada de esto todavía. Prod sigue limpio hasta que se autorice.

## Verificación autónoma 2026-12-17 (sin tocar Prod, nada borrado)

- Commit `b945ce0` (Fase 25). Build Release local: 0 errores, 0 warnings.
- Tests: 142 casos (114 Fact + 6 Theory con 28 InlineData). CI en este commit: Staging run 15 y Prod run 10, pasos Build + Test + Deploy en success.
- `/health` Staging 200 y Prod 200 (`{"status":"ok"}`).
- `POST /api/Admin/limpiar-f004-f005`: la ruta existe (GET responde 405, no 404 ni 500) y el controlador exige `[Authorize(Roles="Admin")]`, así que sin login responde 401. Dormido, NO ejecutado en Prod.
- `ADMIN_PASSWORD`: solo se lee de variable de entorno (`Program.cs`); `appsettings.json` sin passwords; historial sin valores. Fix: el login ya no sugiere password en el placeholder.
- Siguen pendientes solo tus 3 clics (respaldo, ADMIN_PASSWORD en Portal, limpieza por swagger).

## Probar Fases 16-20 en Staging (sin tocar Prod)

1. Fase 16: abre Staging en celular (o DevTools 375px): menú inferior con 5 iconos, botón Más despliega el resto, botón flotante "+" abre Facturas, lista de facturas en tarjetas sin scroll lateral.
2. Fase 17: como Admin abre Configuración, guarda SMTP/WhatsApp (password solo por variable). Pica "Enviar recordatorios ahora": responde enviados N y deja auditoría RECORDATORIO_ENVIADO. La campana muestra conteo y lleva a urgentes.
3. Fase 18: abre Contabilidad, elige mes/año, Ver muestra tabla con IVA cobrado/por cobrar y utilidad. Exportar para contador baja xlsx de 3 hojas. Cerrar mes bloquea editar (prueba editar una factura de ese mes: 400). Reabrir pide REABRIR.
4. Fase 19: en detalle de cliente (Admin) pica "Copiar link", ábrelo en incógnito: ves solo sus facturas y saldo, con PDF por factura. Cambia una letra del token: 404 genérico.
5. Fase 20: abre Estado del sistema: versión, salud, facturas, último respaldo, último deploy.

En Prod NO probar nada de esto todavía. Prod sigue limpio hasta que se autorice.

## Noche 2026-12-17/18: verificación + Fases 26-30 (commits locales, push PENDIENTE)

Verificado sin tocar Prod: build Release 0 errores 0 warnings (2 veces). Staging: /health 200, /manifest.json 200, /sw.js 200, /pagar/token-malo 200 shell con "No encontrado" (el API da 404), /verificar/folio-malo 200 shell con error. Actions: Staging run 15 y Prod run 10 en success sobre b945ce0. Seguridad: sin passwords/CLABE/SMTP/tokens en codigo; ADMIN_PASSWORD solo de entorno. ResumenIA sin division por cero (guardas en factAnt/antCat/facMes). Roles: Configuracion y Equipo solo Admin (Cobranza no entra).

PENDIENTE ambiental (no es codigo): `dotnet test` local bloqueado por el sandbox (VSTest necesita socket) y `git push` bloqueado por el proxy. CI correra los 166 casos al hacer push. Nada se borro, limpieza NO ejecutada.

## Probar Fases 26-30 en Staging en la mañana (sin tocar Prod)

1. Fase 26: en Configuración > Pagos cambia a Prueba y guarda. Genera un link de cobro, ábrelo y pica "Pagar con tarjeta (Prueba)": crea abono "Tarjeta (prueba)" y auditoría PAGO_TARJETA_SIMULADO. Sin keys el botón no sale y el API responde 400.
2. Fase 27: crea un cliente con RFC 12-13, régimen 612, uso G03 y CP 64000 (RFC corto o CP de 4: 400). Crea factura PUE/03: hereda G03. En el detalle pica XML para contador: trae folio, total y NO TIMBRADO.
3. Fase 28: en el header cambia a English/USD: menú y paneles en inglés, montos con US$. Vuelve a Español/MXN. Solo etiquetas, no convierte.
4. Fase 29: como Admin abre Alertas: ve top deudores, top gastos y Exportar Alertas PDF. Con 0 datos no rompe.
5. Fase 30: abre /ayuda.html, busca "respaldo" y filtra. En Estado pica Verificar todo: muestra health, estado y alertas. Lee MANUAL_USUARIO.md y MANUAL_CONTADOR.md.

En Prod NO probar nada de esto todavía. Prod sigue limpio hasta que se autorice.
