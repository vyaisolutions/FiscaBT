# Deploy en Azure App Service — Staging

> Estado real del deploy del 15-dic-2026: funcionando en
> https://fiscabt-staging.azurewebsites.net (West US 2, plan B1 Linux, runtime
> `DOTNETCORE:10.0` con `DOTNET_ROLL_FORWARD=Major` porque la app es net8.0 y
> App Service Linux ya no ofrece runtime 8.0). Base de datos: SQLite en
> `/home/site/wwwroot/fiscabt.db` (migraciones con `Migrate()` al arrancar).
> Nota Windows: empaqueta el zip con `ZipArchive` y `/` en los nombres (el zip de
> `Compress-Archive` trae `\` y Kudu lo rechaza con rsync 23). `/health` y
> `/swagger` responden 200.
>
> Incidente login 500 ya resuelto: las migraciones son SQL Server y `Migrate()`
> falla en silencio sobre SQLite (`no such table: Usuarios`), así que en SQLite
> se usa `EnsureCreated()` y el seed crea `admin@test.com`. Si cambias el nombre
> del `.db`, apunta `ConnectionString__FiscaDb` al archivo nuevo.

Pasos exactos para subir FiscaBT V1 Demo Seguro a Azure App Service en staging.
Sigue siendo demo: sin PAN real, sin ISO 8583 en vivo y sin conexión a PROSA ni a
ningún procesador real. No conectes este ambiente a datos ni dinero reales.

Puerto de la app: **8080**. Ambiente: **Staging** (`ASPNETCORE_ENVIRONMENT=Staging`).
Al arrancar en Staging, la API aplica sola las migraciones con `Migrate()`.

## 0. Variables que vas a usar

```powershell
$RG = "rg-fiscabt-staging"
$LOCATION = "eastus"
$PLAN = "plan-fiscabt-staging"
$APP = "fiscabt-staging"   # Debe ser único en todo Azure
$SQL = "Server=tcp:<tu-sql>.database.windows.net,1433;Database=FiscaBT;User Id=<usuario>;Password=<password>;Encrypt=True"
$JWT = "<secreto-de-al-menos-32-caracteres-unico-de-staging>"
```

## 1. Crear recursos con Azure CLI

```bash
az login
az group create --name rg-fiscabt-staging --location eastus
az appservice plan create --name plan-fiscabt-staging --resource-group rg-fiscabt-staging --sku F1 --is-linux
az webapp create --name fiscabt-staging --resource-group rg-fiscabt-staging --plan plan-fiscabt-staging --runtime "DOTNETCORE:8.0"
```

> El plan F1 es gratuito y compartido. Si el arranque tarda o se queda sin memoria,
> sube el plan a B1, porque el runtime es el mismo y solo cambia el tamaño.

## 2. Variables de entorno requeridas

La API no arranca si falta alguna. Son las mismas que lee `appsettings.Staging.json`
y siempre deben ir como App Settings, nunca en el código:

| Variable | Obligatoria | Para qué |
|---|---|---|
| `ConnectionString__FiscaDb` | Sí | Cadena de conexión a la base de staging |
| `Jwt__Secret` | Sí | Secreto JWT, mínimo 32 caracteres |
| `Jwt__Issuer` | Sí | Emisor del token, ejemplo `FiscaBT` |
| `Jwt__Audience` | Sí | Audiencia del token, ejemplo `FiscaBT-Users` |
| `ASPNETCORE_ENVIRONMENT` | Sí | Debe ser `Staging` para que corra `Migrate()` |
| `ASPNETCORE_URLS` | Sí | Debe ser `http://+:8080` |
| `WEBSITES_PORT` | Sí en contenedor | Puerto 8080 si publicas con Docker |

```bash
az webapp config appsettings set --name fiscabt-staging --resource-group rg-fiscabt-staging --settings \
  ConnectionString__FiscaDb="$SQL" \
  Jwt__Secret="$JWT" \
  Jwt__Issuer="FiscaBT" \
  Jwt__Audience="FiscaBT-Users" \
  ASPNETCORE_ENVIRONMENT="Staging" \
  ASPNETCORE_URLS="http://+:8080" \
  WEBSITES_PORT="8080"
```

## 3. Publicar

Opción A, publish directo:

```bash
dotnet build FiscaBT.sln -c Release
dotnet test FiscaBT.sln -c Release
dotnet publish src/FiscaBT.Api/FiscaBT.Api.csproj -c Release -o ./publish
az webapp deploy --name fiscabt-staging --resource-group rg-fiscabt-staging --src-path ./publish --type zip
```

Si usas `az webapp deploy` con carpeta, primero comprime `./publish` en un `.zip` y
pasa ese archivo en `--src-path`.

Opción B, GitHub Actions: el workflow `.github/workflows/azure-deploy.yml` compila,
corre los tests y publica con el secreto `AZURE_WEBAPP_PUBLISH_PROFILE`.
Descarga ese publish profile desde el portal de la Web App y guárdalo en los
secrets del repo de GitHub, nunca en un archivo del código.

Opción C, Docker: hay un `Dockerfile` .NET 8 que escucha en 8080 con Staging.

```bash
docker build -t fiscabt:staging .
docker run -p 8080:8080 -e ConnectionString__FiscaDb="$SQL" -e Jwt__Secret="$JWT" -e Jwt__Issuer="FiscaBT" -e Jwt__Audience="FiscaBT-Users" fiscabt:staging
```

## 4. Cómo probar

```bash
curl https://<app>.azurewebsites.net/health
curl https://<app>.azurewebsites.net/swagger
curl -X POST https://<app>.azurewebsites.net/api/Auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@test.com","password":"Admin123!"}'
```

- `/health` debe dar `200` con `status` y `version`, porque es público para el balanceador.
- `/swagger` debe abrir la UI, porque en Staging Swagger queda habilitado para el demo.
- El login debe dar `200` y una cookie `fisca_auth` HttpOnly, porque el token ya no
  viaja en el cuerpo de la respuesta.

También prueba el frontend en `https://<app>.azurewebsites.net/` y confirma que el
Dashboard carga. CORS ya permite `localhost:5111` y cualquier subdominio de
`azurewebsites.net`, con credenciales para la cookie.

## 5. Si algo no arranca

```bash
az webapp log tail --name fiscabt-staging --resource-group rg-fiscabt-staging
```

Revisa primero que las 6 variables de la tabla existan y que la base acepte
conexiones desde Azure, porque sin conexión la API no puede migrar ni sembrar el
usuario demo.
