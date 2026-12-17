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
