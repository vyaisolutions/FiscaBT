# Handoff Prod — FiscaBT V1 Demo Seguro

Estado guardado antes de reiniciar la sesión. Solo traspaso de información,
sin cambios a motores ni a producción.

## 1. Staging

- URL: https://fiscabt-staging.azurewebsites.net
- RG: rg-fiscabt-staging
- Plan: plan-fiscabt-staging B1 West US 2
- SQLite: fiscabt.db
- Login: admin@test.com / Admin123! funciona
- Build: 0 errores
- Tests: 40/40

## 2. Prod

- URL: https://fiscabt-prod.azurewebsites.net
- RG: rg-fiscabt-prod
- Plan: plan-fiscabt-prod B1 West US 2
- Estado: Running
- /health: 200
- /swagger: 200

## 3. IMPORTANTE Prod

La base activa y verificada es prod-verify3.db, NO fiscabt-prod.db (esa quedó
vacía de un intento anterior). No cambiar la base sin autorización. No detener
la app. No borrar ADMIN_PASSWORD.

## 4. ADMIN_PASSWORD de Prod

Lo tiene el usuario en Azure Portal > Environment variables. NO lo imprimas,
NO lo leas, NO lo pidas por chat. El usuario ya pudo entrar a Prod con ese
password.

## 5. Verificación Prod ya hecha

- login OK
- cliente creado
- factura total 1160.00
- MDR 40.60
- IVA comisión 6.50
- Neto 1112.90
- Antifraude Score 20 APROBADA
- datos de prueba borrados

## 6. Alcance técnico

No tocar motores, solo selector de proveedor SQL y arranque EnsureCreated()
para SQLite.

## 8. Cambios recientes (solo UI y API segura)

- Cambiar password: `POST /api/Auth/change-password` con `currentPassword` y
  `newPassword` (botón "Cambiar password" en el topbar).
- Respaldo SQLite Admin: `GET /api/Admin/backup-db` con `[Authorize(Roles="Admin")]`
  (botón "Descargar respaldo" en el Dashboard, solo Admin).
- Exportar facturas: `GET /api/Exportaciones/facturas-excel`.
- PDF por factura: `GET /api/Exportaciones/factura/{id}/pdf` (Folio, Cliente, RFC,
  Fecha, Subtotal, IVA, Total, MDR 3.5%, IVA comisión, Neto, Score y Decisión).
- Buscar/filtrar en servidor: `GET /api/Clientes?buscar=` (nombre/RFC) y
  `GET /api/Facturas?buscar=&desde=&hasta=&decision=`.
- Historial del cliente: `GET /api/Clientes/{id}/historial` con facturas, total
  facturado, total neto recibido, cantidad y última factura ("Sin facturas todavía").

## Lotes 2 a 4 (solo Staging, Prod intacto)

**Lote 2:** gráficas del Dashboard (ingresos y comisiones por mes, Top 3), campana
de alertas (REVISION, clientes nuevos 7 días, score > 70), rol `Operador`
(solo lectura del servidor y UI) y `POST /api/Auth/crear-operador` (solo Admin).

**Lote 3:** `FechaVencimiento`, `EstadoCobro` (Pendiente/Pagada/Parcial) y `FechaPago`
en Factura (SQLite con `EnsureCreated()` y parche de columnas), Dashboard con Por
vencer/Vencidas y totales Pendiente por cobrar/Cobrado, filtro por vencimiento,
`POST /api/Facturas/{id}/marcar-pagada` y Reporte mensual
(`GET /api/Reportes/mensual` y exportar a Excel).

**Lote 4:** Auditoría reutiliza la tabla `Auditoria` (Fecha=Cuando, Usuario=Quien,
Accion, Detalle), que registra crear cliente, crear factura, marcar pagada, cambiar
password y exportar; página de Auditoría solo Admin
(`GET /api/Admin/auditoria?usuario=&fecha=`). Validaciones: RFC 12/13, email válido,
subtotal > 0 y folio único por cliente. Admin puede "Borrar datos de prueba"
(Demo/Prueba/Test) con confirmación; clientes reales intactos.

Prod: base activa `prod-verify3.db` sin cambios, `ADMIN_PASSWORD` intacto, app no
detenida. Despliegues: solo Staging en este lote.

## Lotes 5 a 9 (solo Staging, Prod intacto)

- **Lote 5:** Cliente con `Notas` y `Telefono`; detalle con total pagado/pendiente;
  buscador por nombre/RFC/email; `GET /api/Exportaciones/clientes-excel`.
- **Lote 6:** `POST /api/Facturas/{id}/clonar`, `Notas` en Factura, buscador por
  folio/cliente/monto; PDF con marca FiscaBT, cliente completo y "Gracias por su preferencia".
- **Lote 7:** Dashboard con filtro por mes/año, comparativa del mes vs anterior con
  % de cambio, Top 5 clientes y gráficas de barras de los últimos 6 meses.
- **Lote 8:** Página Usuarios solo Admin (`GET /api/Admin/usuarios`, desactivar
  Operador), Operador solo ve Clientes/Facturas/Dashboard y "Cambiar mi password"
  para cualquier usuario.
- **Lote 9:** Admin descarga `respaldo-completo-excel` (Clientes/Facturas/Pagos en 3
  hojas), Admin ve estadísticas (`GET /api/Admin/estadisticas`, total clientes,
  facturas, usuarios y espacio usado), Clientes importa Excel
  (`POST /api/Clientes/importar-excel`) saltando RFC repetidos con mensaje de
  importados/existentes.

Prod: base activa `prod-verify3.db` sin cambios, `ADMIN_PASSWORD` intacto, app no
detenida. Despliegues: solo Staging en estos lotes.

## Lotes 10 a 19 (solo Staging, Prod intacto)

- **10 Cotizaciones:** CRUD con Estado Pendiente/Aceptada/Rechazada,
  `POST /api/Cotizaciones/{id}/convertir-a-factura`, buscador y filtro por estado.
- **11 Conceptos:** tabla `Conceptos` (Nombre, Descripcion, Precio, IVA, Activo) y
  selector que auto-llena precio/descripcion en Factura y Cotizacion.
- **12 Pagos parciales:** Abonos (monto, fecha, Efectivo/Transferencia/Tarjeta),
  saldo 0 marca Pagada, Total/Abonado/Saldo en detalle.
- **13 Recurrentes:** checkbox "Factura Recurrente" Mensual, pagina Recurrentes y
  `POST /api/Facturas/{id}/generar-siguiente-mes`.
- **14 Descuentos y Notas:** `DescuentoPorcentaje` sobre el subtotal, Notas de
  Credito por factura, Total Final = Total - Notas en el detalle.
- **15 Agenda:** calendario mensual con vencimientos en rojo y pagadas en verde,
  click en un dia lista sus facturas.
- **16 Busqueda y atajos:** `GET /api/Busqueda`, Ctrl+K/Ctrl+N/Ctrl+C.
- **17 Personalizacion:** "Mi Empresa" (Admin) en PDF/Excel y Tema Claro/Oscuro
  guardado en `localStorage`.
- **18 Seguridad:** bloqueo de login 5 intentos/15 min ya activo con
  `LOGIN_FALLIDO` en Auditoria; "Cerrar sesion en todos los dispositivos"
  incrementa `SesionVersion` al cambiar password.
- **19 Dashboard Pro:** Flujo de caja (Cobrado - Pendiente), Reporte a PDF,
  Imprimir lista y "Actualizar datos" sin recargar.

Prod: base activa `prod-verify3.db` sin cambios, `ADMIN_PASSWORD` intacto, app no
detenida. Despliegues: solo Staging en estos lotes.

## Lotes 20 a 29 (solo Staging, Prod intacto)

- **20 Proveedores/Gastos:** modulos Proveedores y Gastos, Dashboard con Total
  Gastos del mes y Reportes con Total Gastos y Utilidad (Facturado - Gastos).
- **21 Inventario:** Productos (SKU, Stock Minimo), factura con concepto ligado a
  producto resta stock, alerta roja y "Ajustar Stock" con motivo.
- **22 Por Pagar:** Gasto con Estado Pendiente/Pagado, pagina Cuentas por Pagar y
  tarjeta Total por Pagar.
- **23 Bancos:** Cuentas Bancarias, Abono suma y Gasto pagado resta, pagina
  Movimientos con saldo actual.
- **24 Multi-Empresa:** "Agregar otra empresa", selector arriba (`fisca_empresa`),
  cada empresa con RFC, logo y datos.
- **25 Notificaciones:** vencimiento en 3 dias, stock bajo y gasto pendiente en la
  campana, con "Marcar todas como leidas" (`/api/Notificaciones`).
- **26 Adjuntos:** Archivos en Factura/Cliente/Gasto (PDF/imagen/Excel) en
  `wwwroot/uploads` con Descargar y Eliminar.
- **27 QR/UUID:** `FolioFiscal` (UUID) automatico al crear factura, QR con Folio,
  RFC, Monto y Fecha en el PDF y en el detalle (`qr-svg`).
- **28 Comentarios:** Comentarios con fecha y usuario en Cliente/Factura/Gasto,
  Eliminar comentario solo Admin.
- **29 API/Webhooks:** JSON con token de sesion en `/api/clientes` y
  `/api/facturas`, pagina API Keys (crear y copiar) y Webhooks (solo guarda URL).

Prod: base activa `prod-verify3.db` sin cambios, `ADMIN_PASSWORD` intacto, app no
detenida. Despliegues: solo Staging en estos lotes.

## Lista final Lotes 1 a 30

- **1. Facturas:** CRUD, IVA 16% y `por-cliente`.
- **2. Comisiones:** MDR 3.5%, IVA comision y neto 1112.90.
- **3. Reportes:** resumen, total por cliente y por mes.
- **4. Antifraude:** reglas, score y decision APROBADA/REVISION/RECHAZADA.
- **5. Conciliacion:** subir CSV, CONCILIADA/DIFERENCIA/faltantes.
- **6. Dashboard:** 4 tarjetas, filtro por mes, Top 5 y ultimas conciliaciones.
- **7. Deploy:** Azure Staging, Docker, variables de entorno y `/health`.
- **8. UX/UI:** Fintech Pro navy/teal y layout 1440px.
- **9. Cierre V1:** README final, DEPLOY y verificacion 40/40.
- **10. Cotizaciones:** Convertir a Factura con Estado.
- **11. Conceptos:** selector auto-llena precio/descripcion.
- **12. Abonos:** parciales con saldo y Pagada automatica.
- **13. Recurrentes:** Mensual y Generar siguiente mes.
- **14. Descuentos/Notas:** Credito con Total Final.
- **15. Agenda:** calendario por vencimiento/pagadas.
- **16. Busqueda:** global con Ctrl+K/Ctrl+N/Ctrl+C.
- **17. Personalizacion:** Mi Empresa y Tema guardado.
- **18. Seguridad:** bloqueo login 5/15 y cerrar sesiones.
- **19. Dashboard Pro:** flujo de caja, PDF, imprimir y actualizar.
- **20. Proveedores/Gastos:** con Utilidad.
- **21. Inventario:** stock ligado y Ajustar Stock.
- **22. Por Pagar:** gastos pendientes y Total por Pagar.
- **23. Bancos:** cuentas, abonos/gastos y Movimientos.
- **24. Multi-Empresa:** selector y Agregar otra empresa.
- **25. Notificaciones:** vencimiento 3 dias, stock y gastos.
- **26. Adjuntos:** PDF/imagen/Excel en `uploads`.
- **27. QR/UUID:** FolioFiscal automatico y QR en PDF/detalle.
- **28. Comentarios:** por Cliente/Factura/Gasto, Admin borra.
- **29. API/Webhooks:** API Keys y Webhooks solo guardados.
- **30. Final:** boton "Probar todo" (muestra Todo OK al cargar todas las
  paginas), mensajes de error en rojo bonito y en espanol (sin JSON feo).
- **30b. Fix Probar todo (2026-12-15):** cuadro persistente `probarTodoCuadro`
  en Dashboard: muestra "Probando...", luego "Todo OK - 19 paginas probadas"
  en verde o "Fallo en: [lista]" en rojo, visible minimo 5 s, con boton Cerrar.

Prod: base activa `prod-verify3.db` sin cambios, `ADMIN_PASSWORD` intacto, app no
detenida. Despliegues: solo Staging en este cierre.

## 7. Pendiente

- primer cliente real en Prod
- luego dominio propio

## 8. Como probar Staging

- URL: [Staging FiscaBT](https://fiscabt-staging.azurewebsites.net)
- Usuario: admin@test.com (password solo en App Settings de Azure, no se publica)
- 10 pruebas rapidas:
  1. Entrar con email y password, debe abrir Dashboard.
  2. Crear un cliente con RFC de 13 caracteres.
  3. Crear una factura con subtotal mayor a 0 y ver IVA 16 % en vivo.
  4. Abrir detalle de factura y picar Calcular Comision.
  5. Evaluar Antifraude y ver score con color.
  6. Marcar la factura como Pagada.
  7. Exportar a Excel desde Facturas.
  8. Abrir Reportes, elegir mes y exportar.
  9. Buscar en Auditoria por usuario.
  10. Picar Probar todo y ver cuadro fijo con Todo OK y boton Cerrar.

## 9. Deploy Prod Final 2026-12-16

- Backup previo: `prod-backup-2026-12-16.db` (45,056 bytes, SQLite valido)
  descargado por Kudu antes de tocar Prod. Queda local, no en git.
- Deploy `prod-final.zip` a fiscabt-prod con el mismo codigo verificado en
  Staging: menu grid, cuadro Probar todo, fix Sum SQLite (decimal -> double).
- Base activa `prod-verify3.db` intacta (118,784 bytes tras arranque; crecio
  por tablas nuevas de EnsureCreated). `ADMIN_PASSWORD` sin cambios.
- Verificado: /health 200, HTML trae `probarTodoCuadro` y `mainMenu`,
  endpoints de Reportes responden 401 sin token (no 500), logs de Prod con
  arranque 02:56 UTC y cero excepciones Sum SQLite.
- Pendiente del usuario: login en Prod y picar Probar todo para ver Todo OK.
