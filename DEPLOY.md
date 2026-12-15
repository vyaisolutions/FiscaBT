# Deploy a Staging — FiscaBT V1 Demo Seguro

Pasos para levantar FiscaBT en un ambiente de staging. Esto sigue siendo la V1 Demo
Seguro: sin PAN real, sin ISO 8583 en vivo y sin conexión a PROSA ni a ningún
procesador real. No uses este ambiente con datos ni dinero reales.

## Requisitos

- .NET 8 SDK instalado en el servidor.
- SQL Server accesible desde el servidor, porque la API guarda todo ahí.
- El código de este repo ya clonado en el servidor.

## 1. Variables de entorno necesarias

La API no trae secretos en `appsettings.json`, porque todo sale del entorno.
Sin estas dos variables, la API no arranca:

| Variable | Para qué | Ejemplo |
|---|---|---|
| `ConnectionStrings__Default` | Cadena de conexión a SQL Server | `Server=localhost,1433;Database=FiscaBT;User Id=sa;Password=TU_PASSWORD;TrustServerCertificate=True` |
| `Jwt__Key` | Secreto para firmar el JWT, mínimo 32 caracteres | Un secreto largo y único de staging |

Opcionales:

| Variable | Default | Nota |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Usa `Development` solo si quieres ver Swagger |
| `ASPNETCORE_URLS` | Según perfil | Solo si necesitas cambiar el puerto |

En PowerShell:

```powershell
$env:ConnectionStrings__Default = "Server=localhost,1433;Database=FiscaBT;User Id=sa;Password=TU_PASSWORD;TrustServerCertificate=True"
$env:Jwt__Key = "TU_SECRETO_DE_AL_MENOS_32_CARACTERES"
$env:ASPNETCORE_ENVIRONMENT = "Development"
```

## 2. Base de datos

Aplica las migraciones una sola vez por ambiente, o cuando haya una nueva:

```powershell
dotnet ef database update --project src\FiscaBT.Api --startup-project src\FiscaBT.Api
```

Si no hay usuarios, la API siembra el demo `admin@test.com` / `Admin123!` con rol
Admin al arrancar. Cambia ese acceso en cuanto entres, porque es solo para el demo.

## 3. Puerto y arranque

El perfil `http` escucha en el **puerto 5111**:

```powershell
dotnet build FiscaBT.sln
dotnet test FiscaBT.sln
dotnet run --project src\FiscaBT.Api --launch-profile http
```

Al arrancar deberías ver `Now listening on: http://localhost:5111`.

- Frontend: http://localhost:5111/
- Swagger, solo en Development: http://localhost:5111/swagger

La cookie de sesión es Secure, así que en staging serio sirve la API detrás de HTTPS.
En `http://localhost` los navegadores actuales la aceptan por ser un origen confiable.

## 4. Si el puerto 5111 está ocupado

Síntoma: `dotnet build` o `dotnet run` falla porque el `.exe` está bloqueado o porque
la dirección ya está en uso. Busca quién escucha en el 5111:

```powershell
Get-NetTCPConnection -LocalPort 5111 -State Listen | Select-Object LocalPort, OwningProcess
Get-Process -Id <PID> | Select-Object Id, ProcessName, StartTime
```

Confirma que ese PID sí es `FiscaBT.Api` y no otro servicio, y solo entonces mátalo:

```powershell
Stop-Process -Id <PID> -Force
```

Después repite el build y el arranque del paso 3. Nunca mates un PID solo porque
escucha en un puerto cercano, porque puede ser otro sistema del mismo servidor.

## 5. Verificación rápida de staging

```powershell
curl.exe -s -o NUL -w "%{http_code}" http://localhost:5111/
curl.exe -s -o NUL -w "%{http_code}" http://localhost:5111/swagger/index.html
```

Los dos deben responder `200`. Después entra al frontend, inicia sesión con el
usuario demo y revisa que carguen el Dashboard, Clientes, Facturas y Conciliación.

## 6. Rollback simple

Como es demo, el rollback es volver al commit anterior y repetir los pasos 3 y 4.
Las migraciones ya aplicadas no se borran a mano, porque la base conserva el
historial en `__EFMigrationsHistory`.
