# Plan Prod (para mañana, sin tocar Prod hoy)

Base activa de Prod: `prod-verify3.db`. No cambiarla sin autorización.
`ADMIN_PASSWORD` de Prod solo vive en Azure App Settings. No se publica.

## Pasos

1. **Backup Prod**: en Prod como Admin, Dashboard > Descargar respaldo.
   Guarda el .db con fecha antes de cualquier cambio.
2. **Deploy**: publicar Release, empaquetar zip con `/` y desplegar solo a
   la app de Prod con `az webapp deploy`. No tocar Staging ni Prod hoy.
3. **Health check**: esperar reinicio y pedir `/health` hasta 200.
4. **Probar login**: entrar con el usuario admin de Prod en el navegador.
5. **Probar factura**: crear cliente y factura de prueba, verificar comision
   (ejemplo: Total 1160.00, MDR 40.60, IVA 6.50, Neto 1112.90) y borrarlas.
6. **Rollback si falla**: redesplegar el zip anterior bueno y restaurar el
   .db del paso 1. No borrar `ADMIN_PASSWORD` en ningún caso.

## Comandos (sin secretos)

- `dotnet build FiscaBT.sln` (0 errores)
- `dotnet test FiscaBT.sln` (40/40)
- `az webapp deploy --resource-group <rg-prod> --name <app-prod> --src-path <zip> --type zip`
- Verificar: `/health`, `/swagger`, cuadro Probar todo en Dashboard.

Prod sigue intacto hasta que el usuario ordene el pase.
