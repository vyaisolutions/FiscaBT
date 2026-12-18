# Manual de usuario FiscaBT

Paso a paso para operar el sistema. Solo necesitas tu email y password.

## 1. Entrar y salir

1. Abre la app en tu navegador.
2. Escribe tu email y password y pica **Entrar**. Veras el Dashboard.
3. Arriba veras "Sesion expira en Xh Ym". Pica **Logout** para salir.
4. Para cambiar tu password usa **Cambiar password** en el topbar.

## 2. Crear un cliente

1. Ve a **Clientes**.
2. Llena Nombre, RFC (12 o 13 caracteres) y Email valido.
3. Opcional SAT: regimen fiscal (601, 612, 621, 625, 626), uso CFDI (G03, P01, etc.) y codigo postal de 5 digitos.
4. Pica **Guardar cliente**. Para editar, pica **Editar** en su fila.

## 3. Crear una factura

1. Ve a **Facturas**.
2. Elige el cliente. Si el folio esta vacio, pica **Sugerir**.
3. Escribe el subtotal (mayor a 0). El IVA 16 % y el total se calculan solos.
4. Elige metodo PUE o PPD y forma 01 Efectivo, 03 Transferencia o 04 Tarjeta.
5. Si no pones uso CFDI, se hereda el del cliente (G03 por default).
6. Pica **Crear factura**.

## 4. Cobrar con link

1. Abre el detalle de la factura y pica **Generar link de cobro**.
2. Manda el link al cliente. El ve folio, saldo y datos de transferencia.
3. El cliente puede marcar pagado o, si hay tarjeta en modo prueba, simular el pago con tarjeta.
4. Tu ves el abono en el detalle y el estado cambia a Parcial o Pagada.

## 5. Registrar un abono manual

1. En el detalle de la factura registra el monto del abono.
2. Si el monto supera el saldo, el sistema lo rechaza.
3. Con **Copiar WhatsApp** mandas el recordatorio al cliente.

## 6. Descargar PDF y XML para contador

1. En el detalle de la factura pica **Descargar PDF** (trae sello PAGADA o PENDIENTE y QR de verificacion).
2. Pica **XML para contador** para el archivo CFDI 4.0. Dice NO TIMBRADO y es solo para tu contador.

## 7. Ver reportes

1. Ve a **Reportes**, elige mes y anio.
2. Veras facturado, IVA, comisiones, neto y cantidad de facturas.
3. Exporta a Excel o PDF.
4. En **Contabilidad** ves IVA cobrado y por cobrar; **Cerrar mes** bloquea ediciones de ese mes.

## 8. Respaldar y restaurar (solo Admin)

1. Ve a **Respaldos** y pica **Crear respaldo ahora**.
2. Descarga el `.db` y guardalo con fecha. Debe pesar 100 KB o mas.
3. Para restaurar, escribe RESTAURAR cuando lo pida. Antes se guarda un respaldo previo solo.
4. **Exportar todo en ZIP** baja db, PDFs y Excel juntos.

## 9. Alertas (solo Admin)

1. La campana muestra urgentes: vencidas, clientes nuevos y score alto.
2. En **Alertas** ves vencidas de mas de 30 dias, deudores de mas de $10k, gastos altos y facturas sin abono.
3. Tambien ves Top 5 deudores y Top 5 gastos del mes.
4. **Exportar Alertas PDF** descarga el resumen.

## 10. Idioma, moneda y ayuda

1. Arriba a la derecha cambia **Espanol/English** y **MXN/USD**. Solo cambia etiquetas y simbolo.
2. En el menu pica **Ayuda** y busca por palabra (factura, respaldo, link).
3. En **Estado del sistema** ve version, totales, ultimo respaldo y deploy. **Verificar todo** revisa salud, estado y alertas de una vez.
