# Manual del contador FiscaBT

Guia para el contador: que exportar cada mes, que significa cada reporte y como cerrar el mes.

## 1. Que exportar cada mes

1. **Facturas del mes (Excel):** en Facturas filtra por mes y pica Exportar a Excel. Trae folio, fecha, cliente, RFC, subtotal, IVA, total, MDR, IVA de comision, neto, score y decision.
2. **Reporte mensual (Excel 3 hojas):** en Contabilidad elige mes y anio, pica Exportar para contador. Trae IVA cobrado, IVA por cobrar y utilidad.
3. **Respaldo completo (Excel):** boton Exportar Respaldo Completo a Excel. Trae clientes, facturas, pagos y gastos.
4. **XML por factura:** en el detalle de cada factura, XML para contador. Es CFDI 4.0 basico con la leyenda NO TIMBRADO - SOLO PARA CONTADOR. No es un timbrado valido ante el SAT.

## 2. Que significa cada reporte

- **Facturado:** suma de totales del mes.
- **IVA cobrado:** IVA de facturas marcadas Pagada.
- **IVA por cobrar:** IVA de facturas Pendiente o Parcial.
- **Comisiones (MDR 3.5 %):** costo estimado por cobro con tarjeta mas su IVA. No es un impuesto, es interno.
- **Neto:** facturado menos comisiones e IVA de comision. Es lo que recibe el negocio.
- **Antifraude Score/Decision:** APROBADA, REVISION o RECHAZADA. Es un control interno, no fiscal.
- **PUE:** pago en una sola exhibicion. **PPD:** pago en parcialidades.
- **Forma 01/03/04:** Efectivo, Transferencia, Tarjeta.

## 3. Regimen, uso CFDI y RFC

- El cliente guarda regimen fiscal (601, 612, 621, 625, 626), uso CFDI (G01, G03, P01, S01, etc.) y codigo postal.
- La factura hereda el uso CFDI del cliente si no se indica otro.
- El RFC se valida a 12 o 13 caracteres, pero el sistema NO valida ante el SAT.

## 4. Checklist de cierre mensual

1. Revisa que todas las facturas del mes tengan estado correcto (Pagada, Parcial o Pendiente).
2. Revisa facturas vencidas de mas de 30 dias en Alertas.
3. Exporta facturas del mes, reporte mensual y respaldo completo.
4. Guarda el `.db` del respaldo con fecha.
5. En Contabilidad, **Cerrar mes**. Ya no se podra editar ni borrar de ese mes. Para corregir, pide a un Admin **Reabrir** escribiendo REABRIR.
6. Si algo no cuadra, usa Auditoria para ver quien creo, edito o marco pagos y desde que IP.
