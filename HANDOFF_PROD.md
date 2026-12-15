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

## 7. Pendiente

- primer cliente real en Prod
- luego dominio propio
