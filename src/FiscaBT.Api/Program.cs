using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.IdentityModel.Tokens.Jwt;

var builder = WebApplication.CreateBuilder(args);

// Secretos SOLO por variables de entorno, nunca hardcodeados. En Azure/Staging:
//   ConnectionString__FiscaDb   Jwt__Secret   Jwt__Issuer   Jwt__Audience
// En local se siguen aceptando ConnectionStrings__Default y Jwt__Key.
var connectionString = builder.Configuration["ConnectionString:FiscaDb"]
    ?? builder.Configuration.GetConnectionString("FiscaDb")
    ?? builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Falta ConnectionString__FiscaDb en variables de entorno");
var jwtKey = builder.Configuration["Jwt:Secret"] ?? builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Falta Jwt__Secret (mínimo 32 caracteres) en variables de entorno");

var usarSqlite = connectionString.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase);
builder.Services.AddDbContext<FiscaDbContext>(options =>
    _ = usarSqlite ? options.UseSqlite(connectionString) : options.UseSqlServer(connectionString));

// Normaliza nombres para el código que ya lee Jwt:Key / Default sin tocarlo
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Jwt:Key"] = jwtKey,
    ["ConnectionStrings:Default"] = connectionString
});

builder.Services.AddControllers(options => options.Filters.Add<FiscaBT.Api.Seguridad.SoloVerFiltro>());
builder.Services.AddSingleton<LoginRateLimiter>();

// CORS: frontend local y cualquier subdominio de Azure App Service
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("FiscaCors", policy => policy
        .SetIsOriginAllowed(origin =>
            !string.IsNullOrEmpty(origin) && Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
            (uri.Host == "localhost" || uri.Host.EndsWith(".azurewebsites.net", StringComparison.OrdinalIgnoreCase) ||
             corsOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)))
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwtKey))
        };
        options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token) && context.Request.Cookies.TryGetValue(AuthController.CookieNombre, out var cookie))
                    context.Token = cookie;
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                if (jti == null) return;
                try
                {
                    var db = context.HttpContext.RequestServices.GetRequiredService<FiscaDbContext>();
                    if (await db.TokensRevocados.AnyAsync(t => t.Jti == jti))
                        context.Fail("Token revocado");
                    var email = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
                    var svClaim = context.Principal?.FindFirst("sv")?.Value;
                    if (email != null && svClaim != null && int.TryParse(svClaim, out var sv))
                    {
                        var actual = await db.Usuarios.Where(u => u.Email == email).Select(u => (int?)u.SesionVersion).FirstOrDefaultAsync();
                        if (actual != null && actual.Value != sv) context.Fail("Sesión cerrada en todos los dispositivos");
                    }
                }
                catch { /* Si la tabla aún no existe, no tumbar el demo */ }
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddHostedService<FiscaBT.Api.Servicios.RespaldoNocturnoService>();
builder.Services.AddScoped<FiscaBT.Api.Servicios.IEnviadorCorreo, FiscaBT.Api.Servicios.SmtpEnviador>();
builder.Services.AddHostedService<FiscaBT.Api.Servicios.RecordatoriosDiariosService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Pega tu token JWT aquí. Ejemplo: eyJhbGciOi..."
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});

var app = builder.Build();

// En Staging, las migraciones se aplican solas al arrancar
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<FiscaDbContext>();
    if (usarSqlite)
    {
        await db.Database.EnsureCreatedAsync();
        foreach (var alter in new[]
        {
            "ALTER TABLE Facturas ADD COLUMN FechaVencimiento TEXT NULL",
            "ALTER TABLE Facturas ADD COLUMN EstadoCobro TEXT NOT NULL DEFAULT 'Pendiente'",
            "ALTER TABLE Facturas ADD COLUMN FechaPago TEXT NULL",
            "ALTER TABLE Facturas ADD COLUMN Notas TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Clientes ADD COLUMN Telefono TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Clientes ADD COLUMN Notas TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Usuarios ADD COLUMN Activo INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE Usuarios ADD COLUMN SesionVersion INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE Facturas ADD COLUMN Descripcion TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Facturas ADD COLUMN ConceptoId INTEGER NULL",
            "ALTER TABLE Facturas ADD COLUMN DescuentoPorcentaje TEXT NOT NULL DEFAULT 0",
            "ALTER TABLE Facturas ADD COLUMN EsRecurrente INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Facturas ADD COLUMN Frecuencia TEXT NOT NULL DEFAULT ''",
            "CREATE TABLE IF NOT EXISTS Cotizaciones (Id INTEGER PRIMARY KEY AUTOINCREMENT, ClienteId INTEGER NOT NULL, Folio TEXT NOT NULL, Descripcion TEXT NOT NULL, Subtotal TEXT NOT NULL, Iva TEXT NOT NULL, Total TEXT NOT NULL, Fecha TEXT NOT NULL, Estado TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Conceptos (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, Descripcion TEXT NOT NULL, Precio TEXT NOT NULL, Iva TEXT NOT NULL, Activo INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Abonos (Id INTEGER PRIMARY KEY AUTOINCREMENT, FacturaId INTEGER NOT NULL, Monto TEXT NOT NULL, Fecha TEXT NOT NULL, Metodo TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS NotasCredito (Id INTEGER PRIMARY KEY AUTOINCREMENT, FacturaId INTEGER NOT NULL, Monto TEXT NOT NULL, Motivo TEXT NOT NULL, Fecha TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Empresas (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, Rfc TEXT NOT NULL, Direccion TEXT NOT NULL, Telefono TEXT NOT NULL, Email TEXT NOT NULL)",
            "ALTER TABLE Empresas ADD COLUMN Logo TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Clientes ADD COLUMN EmpresaId INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE Facturas ADD COLUMN EmpresaId INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE Facturas ADD COLUMN FolioFiscal TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Conceptos ADD COLUMN ProductoId INTEGER NULL",
            "CREATE TABLE IF NOT EXISTS Proveedores (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, Rfc TEXT NOT NULL, Email TEXT NOT NULL, Telefono TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Gastos (Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT NOT NULL, ProveedorId INTEGER NOT NULL, Concepto TEXT NOT NULL, Monto TEXT NOT NULL, Categoria TEXT NOT NULL, MetodoPago TEXT NOT NULL, Estado TEXT NOT NULL, CuentaId INTEGER NULL, EmpresaId INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Productos (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, SKU TEXT NOT NULL, Precio TEXT NOT NULL, Stock INTEGER NOT NULL, StockMinimo INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS AjustesStock (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProductoId INTEGER NOT NULL, Cantidad INTEGER NOT NULL, Motivo TEXT NOT NULL, Fecha TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS CuentasBancarias (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, Banco TEXT NOT NULL, SaldoInicial TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Movimientos (Id INTEGER PRIMARY KEY AUTOINCREMENT, CuentaId INTEGER NOT NULL, Fecha TEXT NOT NULL, Descripcion TEXT NOT NULL, Monto TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Notificaciones (Id INTEGER PRIMARY KEY AUTOINCREMENT, Tipo TEXT NOT NULL, Mensaje TEXT NOT NULL, Fecha TEXT NOT NULL, Leida INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ArchivosAdjuntos (Id INTEGER PRIMARY KEY AUTOINCREMENT, EntidadTipo TEXT NOT NULL, EntidadId INTEGER NOT NULL, NombreArchivo TEXT NOT NULL, Ruta TEXT NOT NULL, Fecha TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Comentarios (Id INTEGER PRIMARY KEY AUTOINCREMENT, EntidadTipo TEXT NOT NULL, EntidadId INTEGER NOT NULL, Texto TEXT NOT NULL, Usuario TEXT NOT NULL, Fecha TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ApiKeys (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, ClaveHash TEXT NOT NULL, FechaCreacion TEXT NOT NULL, Activa INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS Webhooks (Id INTEGER PRIMARY KEY AUTOINCREMENT, Url TEXT NOT NULL, Evento TEXT NOT NULL, Activo INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS RecordatoriosEnviados (Id INTEGER PRIMARY KEY AUTOINCREMENT, FacturaId INTEGER NOT NULL, Canal TEXT NOT NULL, Fecha TEXT NOT NULL, CreadaEn TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ConfigValores (Id INTEGER PRIMARY KEY AUTOINCREMENT, Clave TEXT NOT NULL, Valor TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS MesesCerrados (Id INTEGER PRIMARY KEY AUTOINCREMENT, Anio INTEGER NOT NULL, Mes INTEGER NOT NULL, CerradoPor TEXT NOT NULL, Fecha TEXT NOT NULL)",
            "ALTER TABLE Clientes ADD COLUMN PortalToken TEXT NULL",
            "ALTER TABLE Clientes ADD COLUMN RegimenFiscal TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Clientes ADD COLUMN UsoCFDI TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Clientes ADD COLUMN CodigoPostal TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE Facturas ADD COLUMN MetodoPago TEXT NOT NULL DEFAULT 'PUE'",
            "ALTER TABLE Facturas ADD COLUMN FormaPago TEXT NOT NULL DEFAULT '03'",
            "ALTER TABLE Facturas ADD COLUMN UsoCFDI TEXT NOT NULL DEFAULT ''",
            "CREATE TABLE IF NOT EXISTS LinksCobro (Id INTEGER PRIMARY KEY AUTOINCREMENT, FacturaId INTEGER NOT NULL, Token TEXT NOT NULL, Expira TEXT NOT NULL, CreadoEn TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ResumenesIA (Id INTEGER PRIMARY KEY AUTOINCREMENT, Anio INTEGER NOT NULL, Mes INTEGER NOT NULL, Texto TEXT NOT NULL, CreadoEn TEXT NOT NULL)",
            "CREATE INDEX IF NOT EXISTS IX_Facturas_Fecha ON Facturas(Fecha)",
            "CREATE INDEX IF NOT EXISTS IX_Facturas_ClienteId ON Facturas(ClienteId)",
            "CREATE INDEX IF NOT EXISTS IX_Abonos_FacturaId ON Abonos(FacturaId)",
            "CREATE INDEX IF NOT EXISTS IX_Gastos_Fecha ON Gastos(Fecha)"
        })
        {
            try { await db.Database.ExecuteSqlRawAsync(alter); } catch { }
        }
    }
    else if (app.Environment.IsStaging())
        await db.Database.MigrateAsync();
    if (!await db.Usuarios.AnyAsync())
    {
        var seedPassword = builder.Configuration["ADMIN_PASSWORD"]
            ?? builder.Configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(seedPassword) && !app.Environment.IsDevelopment())
            throw new InvalidOperationException("Falta ADMIN_PASSWORD en variables de entorno; no se crea admin seed.");
        if (string.IsNullOrWhiteSpace(seedPassword))
            seedPassword = "Admin123!";
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Admin",
            Email = "admin@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(seedPassword),
            Rol = "Admin"
        });
        await db.SaveChangesAsync();
    }
    var soloVerPassword = builder.Configuration["SOLO_VER_PASSWORD"];
    if (!string.IsNullOrWhiteSpace(soloVerPassword)
        && !await db.Usuarios.AnyAsync(u => u.Rol == "Solo Ver"))
    {
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Solo Ver",
            Email = "solo.ver@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(soloVerPassword),
            Rol = "Solo Ver"
        });
        await db.SaveChangesAsync();
    }
    if (!await db.Empresas.AnyAsync())
    {
        db.Empresas.Add(new Empresa { Nombre = "FiscaBT" });
        await db.SaveChangesAsync();
    }
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "No se pudo ejecutar el seed de usuario admin");
}

// UTF-8: declara charset en cada respuesta HTML (evita mojibake en PROD)
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var contentType = context.Response.ContentType;
        if (contentType != null
            && contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)
            && !contentType.Contains("charset", StringComparison.OrdinalIgnoreCase))
            context.Response.ContentType = "text/html; charset=utf-8";
        return Task.CompletedTask;
    });
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            ctx.Context.Response.Headers.ContentType = "text/html; charset=utf-8";
    }
});

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var rateLimit = new FiscaBT.Api.Servicios.RateLimitService();
app.Use(async (context, next) =>
{
    var rutaApi = context.Request.Path.Value ?? "";
    if (rutaApi.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
    {
        var ipReq = context.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
        if (!rateLimit.Permitir(ipReq, DateTime.UtcNow))
        {
            context.Response.StatusCode = 429;
            await context.Response.WriteAsync("Demasiadas solicitudes, intenta en un minuto");
            return;
        }
    }
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";
    await next();
});

app.UseCors("FiscaCors");

app.UseHttpsRedirection();

app.UseAuthentication(); // <- ESTO TAMBIEN TE FALTABA
app.UseAuthorization();

// Operador solo lectura: puede ver, pero no crear, editar, borrar, exportar ni cambiar password
app.Use(async (context, next) =>
{
    if (context.User.IsInRole("Operador"))
    {
        var path = context.Request.Path.Value ?? "";
        var esLectura = HttpMethods.IsGet(context.Request.Method);
        var bloqueado =
            path.StartsWith("/api/Admin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/Exportaciones", StringComparison.OrdinalIgnoreCase) ||
            (!esLectura && (path.StartsWith("/api/Clientes", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/api/Facturas", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/api/Comisiones", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/api/Antifraude", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/api/Conciliacion", StringComparison.OrdinalIgnoreCase)));
        if (bloqueado)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("El rol Operador solo puede ver");
            return;
        }
    }
    await next();
});

var version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0";
app.MapGet("/health", () => Results.Json(new { status = "ok", version })).AllowAnonymous();
app.MapGet("/c/{token}", (string token, IWebHostEnvironment env) =>
    Results.File(Path.Combine(env.WebRootPath, "portal.html"), "text/html; charset=utf-8")).AllowAnonymous();
app.MapGet("/pagar/{token}", (string token, IWebHostEnvironment env) =>
    Results.File(Path.Combine(env.WebRootPath, "pagar.html"), "text/html; charset=utf-8")).AllowAnonymous();
app.MapGet("/verificar/{codigo}", (string codigo, IWebHostEnvironment env) =>
    Results.File(Path.Combine(env.WebRootPath, "verificar.html"), "text/html; charset=utf-8")).AllowAnonymous();

app.MapControllers();

app.Run();
