using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly FiscaDbContext _db;
    private readonly IWebHostEnvironment? _env;
    private readonly Microsoft.Extensions.Configuration.IConfiguration? _config;
    public AdminController(FiscaDbContext db, IWebHostEnvironment? env = null, Microsoft.Extensions.Configuration.IConfiguration? config = null) { _db = db; _env = env; _config = config; }

    [HttpGet("empresa")]
    public async Task<IActionResult> Empresa()
    {
        var e = await _db.Empresas.FirstOrDefaultAsync();
        if (e == null) { e = new FiscaBT.Api.Models.Empresa(); _db.Empresas.Add(e); await _db.SaveChangesAsync(); }
        return Ok(e);
    }

    [HttpPost("empresas")]
    public async Task<IActionResult> CrearEmpresa(FiscaBT.Api.Models.Empresa datos)
    {
        var e = new FiscaBT.Api.Models.Empresa { Nombre = datos.Nombre, Rfc = datos.Rfc, Direccion = datos.Direccion, Telefono = datos.Telefono, Email = datos.Email, Logo = datos.Logo };
        _db.Empresas.Add(e);
        await _db.SaveChangesAsync();
        return Ok(e);
    }

    private static string? ValidarEmpresa(FiscaBT.Api.Models.Empresa datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre)) return "Falta Nombre";
        var rfc = (datos.Rfc ?? "").Trim();
        if (rfc.Length < 12 || rfc.Length > 13) return "RFC debe tener 12-13 caracteres";
        var tel = new string((datos.Telefono ?? "").Where(char.IsDigit).ToArray());
        if (tel.Length != 10) return "TelÃ©fono debe tener 10 dÃ­gitos";
        var email = (datos.Email ?? "").Trim();
        try { _ = new System.Net.Mail.MailAddress(email); }
        catch { return "Email no vÃ¡lido"; }
        if (string.IsNullOrWhiteSpace(datos.Direccion)) return "Falta DirecciÃ³n";
        return null;
    }

    [HttpPut("empresa")]
    public async Task<IActionResult> GuardarEmpresa(FiscaBT.Api.Models.Empresa datos)
    {
        var error = ValidarEmpresa(datos);
        if (error != null) return BadRequest(error);
        var e = await _db.Empresas.FirstOrDefaultAsync();
        if (e == null) { e = new FiscaBT.Api.Models.Empresa(); _db.Empresas.Add(e); }
        e.Nombre = datos.Nombre; e.Rfc = datos.Rfc; e.Direccion = datos.Direccion; e.Telefono = datos.Telefono; e.Email = datos.Email; e.Logo = datos.Logo;
        await _db.SaveChangesAsync();
        return Ok(e);
    }

    [HttpGet("usuarios")]
    public async Task<IActionResult> Usuarios()
    {
        return Ok(await _db.Usuarios.OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.Nombre, u.Email, u.Rol, u.Activo })
            .ToListAsync());
    }

    [HttpPost("usuarios/{id}/desactivar")]
    public async Task<IActionResult> DesactivarUsuario(int id)
    {
        var u = await _db.Usuarios.FindAsync(id);
        if (u == null) return NotFound();
        if (u.Rol == "Admin") return BadRequest("No se puede desactivar un Admin");
        u.Activo = false;
        u.SesionVersion++;
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "DESACTIVAR_OPERADOR",
            Detalle = u.Email,
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { u.Id, u.Email, u.Rol, u.Activo });
    }
    [HttpPost("usuarios")]
    public async Task<IActionResult> CrearUsuario([FromBody] CrearUsuarioDto datos)
    {
        var rol = (datos.Rol ?? "").Trim();
        if (rol != "Cobranza" && rol != "Solo Ver" && rol != "Operador")
            return BadRequest("Rol invalido, usa Cobranza, Solo Ver u Operador");
        if (string.IsNullOrWhiteSpace(datos.Email) || !datos.Email.Contains("@"))
            return BadRequest("Email no valido");
        if (await _db.Usuarios.AnyAsync(u => u.Email == datos.Email))
            return BadRequest("Ya existe ese email");
        var password = string.IsNullOrWhiteSpace(datos.Password) ? GenerarPassword() : datos.Password;
        var errores = FiscaBT.Api.Servicios.PasswordPolicy.Validar(password);
        if (errores.Count > 0)
            return BadRequest(string.Join(" ", errores));
        var u = new FiscaBT.Api.Models.Usuario
        {
            Nombre = string.IsNullOrWhiteSpace(datos.Nombre) ? datos.Email : datos.Nombre,
            Email = datos.Email.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Rol = rol
        };
        _db.Usuarios.Add(u);
        AuditarRespaldo("CREAR_USUARIO", u.Email + " rol " + rol);
        await _db.SaveChangesAsync();
        return Ok(new { u.Id, u.Email, u.Rol, passwordGenerado = string.IsNullOrWhiteSpace(datos.Password) ? password : null });
    }

    private static string GenerarPassword()
    {
        const string letras = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var bytes = new byte[16];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        var sb = new System.Text.StringBuilder(18);
        sb.Append('A');
        foreach (var b in bytes) sb.Append(letras[b % letras.Length]);
        sb.Append('1');
        return sb.ToString();
    }

    public record CrearUsuarioDto(string? Nombre, string? Email, string? Rol, string? Password);

    [HttpGet("estadisticas")]
    public async Task<IActionResult> Estadisticas()
    {
        long espacio = 0;
        var centro = _db.Database.GetConnectionString() ?? "";
        var i = centro.IndexOf("Data Source=", StringComparison.OrdinalIgnoreCase);
        if (i >= 0)
        {
            try
            {
                var p = centro.Substring(i + 12).Split(';')[0].Trim();
                if (System.IO.File.Exists(p)) espacio = new System.IO.FileInfo(p).Length;
            }
            catch { }
        }
        return Ok(new
        {
            TotalClientes = await _db.Clientes.CountAsync(),
            TotalFacturas = await _db.Facturas.CountAsync(),
            TotalUsuarios = await _db.Usuarios.CountAsync(),
            EspacioUsadoBytes = espacio
        });
    }

    [HttpGet("auditoria")]
    public async Task<IActionResult> Auditoria(string? usuario, DateTime? fecha)
    {
        var q = _db.Auditoria.AsQueryable();
        if (!string.IsNullOrWhiteSpace(usuario))
            q = q.Where(a => a.Quien.Contains(usuario.Trim()));
        if (fecha.HasValue)
            q = q.Where(a => a.Cuando.Date == fecha.Value.Date);
        var rows = await q.OrderByDescending(a => a.Cuando).Take(500)
            .Select(a => new { Fecha = a.Cuando, Usuario = a.Quien, a.Accion, a.Detalle, Ip = a.Ip })
            .ToListAsync();
        return Ok(rows);
    }

    [HttpPost("borrar-datos-prueba")]
    public async Task<IActionResult> BorrarDatosPrueba()
    {
        if (_env != null && _env.IsProduction())
            return BadRequest("No disponible en Prod");

        var clientes = await _db.Clientes
            .Where(c => c.Nombre.Contains("Demo") || c.Nombre.Contains("Prueba") || c.Nombre.Contains("Test") ||
                        c.Nombre.Contains("demo") || c.Nombre.Contains("prueba") || c.Nombre.Contains("test") ||
                        c.Nombre.Contains("PRUEBA") || c.Rfc.StartsWith("CPRU"))
            .ToListAsync();
        var ids = clientes.Select(c => c.Id).ToList();
        var facturas = await _db.Facturas.Where(f => ids.Contains(f.ClienteId) || f.Folio.StartsWith("PRUEBA-")).ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        _db.Abonos.RemoveRange(await _db.Abonos.Where(a => facturaIds.Contains(a.FacturaId)).ToListAsync());
        _db.NotasCredito.RemoveRange(await _db.NotasCredito.Where(n => facturaIds.Contains(n.FacturaId)).ToListAsync());
        _db.Comisiones.RemoveRange(await _db.Comisiones.Where(c => facturaIds.Contains(c.FacturaId)).ToListAsync());
        _db.Antifraude.RemoveRange(await _db.Antifraude.Where(a => facturaIds.Contains(a.FacturaId)).ToListAsync());
        _db.Conciliacion.RemoveRange(await _db.Conciliacion.Where(c => c.FacturaId != null && facturaIds.Contains(c.FacturaId.Value)).ToListAsync());
        _db.Facturas.RemoveRange(facturas);
        _db.Clientes.RemoveRange(clientes);
        var proveedoresPrueba = await _db.Proveedores.Where(p => p.Nombre.Contains("PRUEBA")).ToListAsync();
        var proveedorIds = proveedoresPrueba.Select(p => p.Id).ToList();
        _db.Gastos.RemoveRange(await _db.Gastos.Where(g => proveedorIds.Contains(g.ProveedorId) || g.Concepto.Contains("PRUEBA")).ToListAsync());
        _db.Proveedores.RemoveRange(proveedoresPrueba);
        var empresa = await _db.Empresas.FirstOrDefaultAsync();
        if (empresa != null && empresa.Rfc == "VYAS260101ABC")
        {
            empresa.Nombre = "FiscaBT"; empresa.Rfc = ""; empresa.Direccion = ""; empresa.Telefono = ""; empresa.Email = ""; empresa.Logo = "";
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "BORRAR_DATOS_PRUEBA",
            Detalle = $"Clientes borrados: {clientes.Count}, Facturas borradas: {facturas.Count}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { clientesBorrados = clientes.Count, facturasBorradas = facturas.Count });
    }

    [HttpPost("limpiar-f004-f005")]
    public async Task<ActionResult> LimpiarF004F005()
    {
        var folios = new[] { "F-004", "F-005" };
        var facturas = await _db.Facturas.Where(f => folios.Contains(f.Folio)).ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        _db.Abonos.RemoveRange(await _db.Abonos.Where(a => facturaIds.Contains(a.FacturaId)).ToListAsync());
        _db.NotasCredito.RemoveRange(await _db.NotasCredito.Where(n => facturaIds.Contains(n.FacturaId)).ToListAsync());
        _db.Comisiones.RemoveRange(await _db.Comisiones.Where(c => facturaIds.Contains(c.FacturaId)).ToListAsync());
        _db.Antifraude.RemoveRange(await _db.Antifraude.Where(a => facturaIds.Contains(a.FacturaId)).ToListAsync());
        _db.Conciliacion.RemoveRange(await _db.Conciliacion.Where(c => c.FacturaId != null && facturaIds.Contains(c.FacturaId.Value)).ToListAsync());
        _db.Facturas.RemoveRange(facturas);
        await _db.SaveChangesAsync();
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.Nombre.ToUpper() == "DONALDO GONZALES");
        var clienteBorrado = false;
        if (cliente != null && !await _db.Facturas.AnyAsync(f => f.ClienteId == cliente.Id))
        {
            _db.Clientes.Remove(cliente);
            clienteBorrado = true;
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "LIMPIEZA_F004_F005",
            Detalle = $"Fac {facturas.Count} Cli {(clienteBorrado ? 1 : 0)}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { facturasBorradas = facturas.Count, clienteBorrado, folios });
    }
    [HttpPost("seed-prueba")]
    public async Task<IActionResult> SeedPrueba()
    {
        if (_env != null && _env.IsProduction())
            return BadRequest("No disponible en Prod");
        var creados = new { proveedores = 0, clientes = 0, facturas = 0, gastos = 0, pagos = 0 };
        var nProv = 0; var nCli = 0; var nFac = 0; var nGas = 0; var nPag = 0;

        var empresa = await _db.Empresas.FirstOrDefaultAsync();
        if (empresa == null) { empresa = new FiscaBT.Api.Models.Empresa(); _db.Empresas.Add(empresa); }
        if (empresa.Rfc != "VYAS260101ABC")
        {
            empresa.Nombre = "VyAISolutions"; empresa.Rfc = "VYAS260101ABC";
            empresa.Direccion = "Santa Yolanda 123"; empresa.Telefono = "8135789560"; empresa.Email = "contacto@vyasolutions.com";
        }

        var proveedoresDatos = new[]
        {
            (Nombre: "[PRUEBA] Office Depot", Rfc: "ODM260101AA1"),
            (Nombre: "[PRUEBA] Amazon MÃ©xico", Rfc: "AMZ260101BB2"),
            (Nombre: "[PRUEBA] Telcel", Rfc: "TEL260101CC3")
        };
        var proveedores = new List<FiscaBT.Api.Models.Proveedor>();
        foreach (var d in proveedoresDatos)
        {
            var p = await _db.Proveedores.FirstOrDefaultAsync(x => x.Nombre == d.Nombre);
            if (p == null) { p = new FiscaBT.Api.Models.Proveedor { Nombre = d.Nombre, Rfc = d.Rfc }; _db.Proveedores.Add(p); nProv++; }
            proveedores.Add(p);
        }
        await _db.SaveChangesAsync();

        var clientesDatos = new[]
        {
            (Nombre: "[PRUEBA] Cliente Prueba 1", Rfc: "CPRU260101AAA"),
            (Nombre: "[PRUEBA] Cliente Prueba 2", Rfc: "CPRU260101BBB"),
            (Nombre: "[PRUEBA] Cliente Prueba 3", Rfc: "CPRU260101CCC")
        };
        var clientes = new List<FiscaBT.Api.Models.Cliente>();
        foreach (var d in clientesDatos)
        {
            var c = await _db.Clientes.FirstOrDefaultAsync(x => x.Rfc == d.Rfc);
            if (c == null) { c = new FiscaBT.Api.Models.Cliente { Nombre = d.Nombre, Rfc = d.Rfc, Email = "prueba@test.com", CreadoEn = new DateTime(2026, 12, 2) }; _db.Clientes.Add(c); nCli++; }
            clientes.Add(c);
        }
        await _db.SaveChangesAsync();

        var facturasDatos = new[]
        {
            (Folio: "PRUEBA-001", Cliente: 0, Subtotal: 1000m, Estado: "Pagada", Fecha: new DateTime(2026, 12, 10)),
            (Folio: "PRUEBA-002", Cliente: 1, Subtotal: 5000m, Estado: "Pendiente", Fecha: new DateTime(2026, 12, 11)),
            (Folio: "PRUEBA-003", Cliente: 2, Subtotal: 2000m, Estado: "Pagada", Fecha: new DateTime(2026, 12, 12))
        };
        var facturasCreadas = new List<FiscaBT.Api.Models.Factura>();
        foreach (var d in facturasDatos)
        {
            var cliente = clientes[d.Cliente];
            var f = await _db.Facturas.FirstOrDefaultAsync(x => x.Folio == d.Folio && x.ClienteId == cliente.Id);
            if (f == null)
            {
                var (iva, total) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularFactura(d.Subtotal);
                f = new FiscaBT.Api.Models.Factura
                {
                    ClienteId = cliente.Id,
                    Folio = d.Folio,
                    Subtotal = d.Subtotal,
                    Iva = iva,
                    Total = total,
                    Fecha = d.Fecha,
                    EstadoCobro = d.Estado,
                    Status = d.Estado,
                    FechaPago = d.Estado == "Pagada" ? d.Fecha : null,
                    FechaVencimiento = d.Fecha.AddDays(15),
                    FolioFiscal = Guid.NewGuid().ToString()
                };
                _db.Facturas.Add(f); nFac++;
            }
            facturasCreadas.Add(f);
        }
        await _db.SaveChangesAsync();

        var gastosDatos = new[]
        {
            (Proveedor: 0, Concepto: "[PRUEBA] PapelerÃ­a", Monto: 500m, Categoria: "PapelerÃ­a"),
            (Proveedor: 2, Concepto: "[PRUEBA] Internet", Monto: 1200m, Categoria: "Internet"),
            (Proveedor: 1, Concepto: "[PRUEBA] PapelerÃ­a Amazon", Monto: 800m, Categoria: "PapelerÃ­a")
        };
        foreach (var d in gastosDatos)
        {
            var prov = proveedores[d.Proveedor];
            if (!await _db.Gastos.AnyAsync(g => g.Concepto == d.Concepto && g.ProveedorId == prov.Id))
            {
                _db.Gastos.Add(new FiscaBT.Api.Models.Gasto { ProveedorId = prov.Id, Concepto = d.Concepto, Monto = d.Monto, Categoria = d.Categoria, MetodoPago = "Tarjeta", Estado = "Pendiente", Fecha = new DateTime(2026, 12, 12) });
                nGas++;
            }
        }
        await _db.SaveChangesAsync();

        var primera = facturasCreadas[0];
        if (!await _db.Abonos.AnyAsync(a => a.FacturaId == primera.Id))
        {
            _db.Abonos.Add(new FiscaBT.Api.Models.Abono { FacturaId = primera.Id, Monto = primera.Total, Fecha = new DateTime(2026, 12, 12), Metodo = "Transferencia" });
            nPag++;
        }
        await _db.SaveChangesAsync();

        var totalCreados = nProv + nCli + nFac + nGas + nPag;
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "SEED_PRUEBA",
            Detalle = $"Prov {nProv} Cli {nCli} Fac {nFac} Gas {nGas} Pag {nPag}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        creados = new { proveedores = nProv, clientes = nCli, facturas = nFac, gastos = nGas, pagos = nPag };
        return Ok(new
        {
            mensaje = totalCreados == 0 ? "Ya tienes datos de prueba" : "Datos de prueba cargados",
            yaExistian = totalCreados == 0,
            creados
        });
    }

    [HttpGet("backup-db")]
    public async Task<IActionResult> BackupDb()
    {
        var connectionString = _db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString) ||
            !connectionString.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El respaldo solo estÃ¡ disponible con SQLite");

        var tempRoot = Path.Combine(Path.GetTempPath(), "fiscabt-backups");
        Directory.CreateDirectory(tempRoot);
        var tempFile = Path.Combine(tempRoot, $"fiscabt-{Guid.NewGuid():N}.db");

        try
        {
            using (var source = new SqliteConnection(connectionString))
            using (var dest = new SqliteConnection($"Data Source={tempFile}"))
            {
                await source.OpenAsync();
                await dest.OpenAsync();
                source.BackupDatabase(dest);
            }
            var bytes = await System.IO.File.ReadAllBytesAsync(tempFile);
            return File(bytes, "application/octet-stream", $"fiscabt-respaldo-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
        }
        finally
        {
            try { if (System.IO.File.Exists(tempFile)) System.IO.File.Delete(tempFile); } catch { }
        }
    }
    private string CarpetaRespaldos()
    {
        var root = _env?.ContentRootPath ?? Directory.GetCurrentDirectory();
        return FiscaBT.Api.Servicios.RespaldoService.Carpeta(root);
    }

    private void AuditarRespaldo(string accion, string detalle)
    {
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = accion,
            Detalle = detalle,
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? ""
        });
    }

    [HttpGet("respaldos")]
    public IActionResult Respaldos()
    {
        return Ok(FiscaBT.Api.Servicios.RespaldoService.Listar(CarpetaRespaldos()));
    }

    [HttpPost("respaldos")]
    public async Task<IActionResult> CrearRespaldo()
    {
        var cs = _db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs) ||
            !cs.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El respaldo solo esta disponible con SQLite");
        var destino = await FiscaBT.Api.Servicios.RespaldoService.CrearRespaldoAsync(cs, CarpetaRespaldos());
        AuditarRespaldo("CREAR_RESPALDO", Path.GetFileName(destino));
        await _db.SaveChangesAsync();
        return Ok(new { archivo = Path.GetFileName(destino) });
    }

    [HttpGet("respaldos/{nombre}")]
    public async Task<IActionResult> DescargarRespaldo(string nombre)
    {
        if (!FiscaBT.Api.Servicios.RespaldoService.NombreValido(nombre)) return BadRequest("Nombre invalido");
        var ruta = Path.Combine(CarpetaRespaldos(), nombre);
        if (!System.IO.File.Exists(ruta)) return NotFound();
        var bytes = await System.IO.File.ReadAllBytesAsync(ruta);
        return File(bytes, "application/octet-stream", nombre);
    }

    [HttpPost("respaldos/restaurar")]
    public async Task<IActionResult> RestaurarRespaldo([FromBody] RestaurarDto datos)
    {
        if (datos?.Confirmacion != "RESTAURAR")
            return BadRequest("Escribe RESTAURAR para confirmar");
        if (!FiscaBT.Api.Servicios.RespaldoService.NombreValido(datos.Nombre))
            return BadRequest("Nombre invalido");
        var cs = _db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs) ||
            !cs.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Restaurar solo esta disponible con SQLite");
        var origen = Path.Combine(CarpetaRespaldos(), datos.Nombre);
        if (!System.IO.File.Exists(origen)) return NotFound();
        var vivo = cs.Trim().Substring("Data Source=".Length).Split(';')[0].Trim();
        if (!Path.IsPathRooted(vivo))
            vivo = Path.Combine(_env?.ContentRootPath ?? Directory.GetCurrentDirectory(), vivo);
        var previo = await FiscaBT.Api.Servicios.RespaldoService.CrearRespaldoAsync(cs, CarpetaRespaldos());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            System.IO.File.Copy(origen, vivo, overwrite: true);
            foreach (var ext in new[] { "-wal", "-shm", "-journal" })
            {
                try { var f = vivo + ext; if (System.IO.File.Exists(f)) System.IO.File.Delete(f); } catch { }
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        AuditarRespaldo("RESTAURAR_RESPALDO", datos.Nombre + " (previo: " + Path.GetFileName(previo) + ")");
        await _db.SaveChangesAsync();
        return Ok(new { restaurado = datos.Nombre, respaldoPrevio = Path.GetFileName(previo) });
    }

    public record RestaurarDto(string Nombre, string Confirmacion);

    private Microsoft.Extensions.Configuration.IConfiguration ConfigOrEmpty()
    {
        if (_config != null) return _config;
        return new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
    }

    [HttpGet("configuracion")]
    public async Task<IActionResult> Configuracion()
    {
        var cfg = ConfigOrEmpty();
        var host = await FiscaBT.Api.Servicios.SmtpEnviador.LeerAsync(_db, cfg, "SmtpHost") ?? "";
        var puerto = await FiscaBT.Api.Servicios.SmtpEnviador.LeerAsync(_db, cfg, "SmtpPort") ?? "587";
        var usuario = await FiscaBT.Api.Servicios.SmtpEnviador.LeerAsync(_db, cfg, "SmtpUser") ?? "";
        var whatsapp = await FiscaBT.Api.Servicios.SmtpEnviador.LeerAsync(_db, cfg, "WhatsappNumero") ?? "";
        var logoUrl = (await _db.ConfigValores.FirstOrDefaultAsync(c => c.Clave == "LogoPath"))?.Valor ?? "";
        var firmaUrl = (await _db.ConfigValores.FirstOrDefaultAsync(c => c.Clave == "FirmaPath"))?.Valor ?? "";
        return Ok(new
        {
            smtpHost = host,
            smtpPort = puerto,
            smtpUser = usuario,
            passConfigurado = !string.IsNullOrWhiteSpace(cfg["SMTP_PASSWORD"]),
            whatsappNumero = whatsapp,
            logoUrl, firmaUrl
        });
    }

    [HttpPost("configuracion")]
    public async Task<IActionResult> GuardarConfiguracion([FromBody] ConfigDto datos)
    {
        await GuardarValor("SmtpHost", datos.SmtpHost);
        await GuardarValor("SmtpPort", datos.SmtpPort);
        await GuardarValor("SmtpUser", datos.SmtpUser);
        await GuardarValor("WhatsappNumero", datos.WhatsappNumero);
        AuditarRespaldo("GUARDAR_CONFIG", "SMTP/WhatsApp");
        await _db.SaveChangesAsync();
        return Ok(new { guardado = true });
    }

    private async Task GuardarValor(string clave, string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        var existente = await _db.ConfigValores.FirstOrDefaultAsync(c => c.Clave == clave);
        if (existente == null) _db.ConfigValores.Add(new FiscaBT.Api.Models.ConfigValor { Clave = clave, Valor = valor.Trim() });
        else existente.Valor = valor.Trim();
    }

    [HttpPost("enviar-recordatorios")]
    public async Task<IActionResult> EnviarRecordatorios()
    {
        var correo = new FiscaBT.Api.Servicios.SmtpEnviador(ConfigOrEmpty(), _db);
        var enviados = await FiscaBT.Api.Servicios.RecordatorioService.EnviarPendientesAsync(_db, correo, DateTime.Today,
            (accion, detalle) =>
            {
                AuditarRespaldo(accion, detalle);
                return Task.CompletedTask;
            });
        return Ok(new { enviados });
    }

    public record ConfigDto(string? SmtpHost, string? SmtpPort, string? SmtpUser, string? WhatsappNumero);

    [HttpGet("configuracion/pagos")]
    public async Task<IActionResult> ConfigPagos()
    {
        var cfg = ConfigOrEmpty();
        var modoDb = await _db.ConfigValores.Where(c => c.Clave == "ModoPago").Select(c => c.Valor).FirstOrDefaultAsync();
        var modo = (string.IsNullOrWhiteSpace(modoDb) ? null : modoDb) ?? cfg["MODO_PAGO"] ?? "manual";
        return Ok(new
        {
            modoPago = modo.Trim().ToLowerInvariant(),
            stripeConfigurado = !string.IsNullOrWhiteSpace(cfg["STRIPE_SECRET_KEY"]),
            stripePublicConfigurado = !string.IsNullOrWhiteSpace(cfg["STRIPE_PUBLIC_KEY"]),
            mercadoPagoConfigurado = !string.IsNullOrWhiteSpace(cfg["MERCADO_PAGO_TOKEN"])
        });
    }

    [HttpPost("configuracion/pagos")]
    public async Task<IActionResult> GuardarConfigPagos([FromBody] PagosDto datos)
    {
        var modo = (datos.ModoPago ?? "").Trim().ToLowerInvariant();
        if (modo != "manual" && modo != "prueba")
            return BadRequest("Modo invalido: usa manual o prueba (live deshabilitado)");
        await GuardarValor("ModoPago", modo);
        AuditarRespaldo("GUARDAR_PAGOS", "ModoPago=" + modo);
        await _db.SaveChangesAsync();
        return Ok(new { guardado = true, modoPago = modo });
    }

    public record PagosDto(string? ModoPago);

    [HttpGet("configuracion/regional")]
    public async Task<IActionResult> ConfigRegional()
    {
        var cfg = ConfigOrEmpty();
        var idiomaDb = await _db.ConfigValores.Where(c => c.Clave == "Idioma").Select(c => c.Valor).FirstOrDefaultAsync();
        var monedaDb = await _db.ConfigValores.Where(c => c.Clave == "Moneda").Select(c => c.Valor).FirstOrDefaultAsync();
        var idioma = ((string.IsNullOrWhiteSpace(idiomaDb) ? null : idiomaDb) ?? cfg["FISCA_IDIOMA"] ?? "es").Trim().ToLowerInvariant();
        var moneda = ((string.IsNullOrWhiteSpace(monedaDb) ? null : monedaDb) ?? cfg["FISCA_MONEDA"] ?? "MXN").Trim().ToUpperInvariant();
        if (idioma != "es" && idioma != "en") idioma = "es";
        if (moneda != "MXN" && moneda != "USD") moneda = "MXN";
        return Ok(new { idioma, moneda });
    }

    [HttpPost("configuracion/regional")]
    public async Task<IActionResult> GuardarConfigRegional([FromBody] RegionalDto datos)
    {
        var idioma = (datos.Idioma ?? "").Trim().ToLowerInvariant();
        var moneda = (datos.Moneda ?? "").Trim().ToUpperInvariant();
        if (idioma != "es" && idioma != "en") return BadRequest("Idioma invalido: usa es o en");
        if (moneda != "MXN" && moneda != "USD") return BadRequest("Moneda invalida: usa MXN o USD");
        await GuardarValor("Idioma", idioma);
        await GuardarValor("Moneda", moneda);
        AuditarRespaldo("GUARDAR_REGIONAL", $"Idioma={idioma} Moneda={moneda}");
        await _db.SaveChangesAsync();
        return Ok(new { guardado = true, idioma, moneda });
    }

    public record RegionalDto(string? Idioma, string? Moneda);

    [HttpGet("estado")]
    public async Task<IActionResult> Estado()
    {
        string salud;
        int totalFacturas = 0;
        try
        {
            totalFacturas = await _db.Facturas.CountAsync();
            salud = "ok";
        }
        catch
        {
            salud = "error";
        }
        string? ultimoRespaldo = null;
        long pesoRespaldo = 0;
        try
        {
            var ultimo = FiscaBT.Api.Servicios.RespaldoService.Listar(CarpetaRespaldos()).FirstOrDefault();
            if (ultimo != null) { ultimoRespaldo = ultimo.Nombre; pesoRespaldo = ultimo.PesoBytes; }
        }
        catch { }
        var ensamblado = typeof(Program).Assembly;
        var version = ensamblado.GetName().Version?.ToString() ?? "1.0.0";
        var commit = System.Environment.GetEnvironmentVariable("COMMIT_SHA") ?? "ver GitHub Actions";
        DateTime ultimoDeploy;
        try { ultimoDeploy = System.IO.File.GetLastWriteTimeUtc(ensamblado.Location); }
        catch { ultimoDeploy = DateTime.UtcNow; }
        var totalClientes = 0;
        var totalUsuarios = 0;
        try
        {
            totalClientes = await _db.Clientes.CountAsync();
            totalUsuarios = await _db.Usuarios.CountAsync();
        }
        catch { }
        return Ok(new
        {
            version, commit, salud, facturas = totalFacturas, clientes = totalClientes, usuarios = totalUsuarios, ultimoRespaldo,
            pesoRespaldoBytes = pesoRespaldo, ultimoDeploy,
            tests = "Ver workflow Deploy en GitHub Actions"
        });
    }

    [HttpPost("configuracion/logo")]
    public async Task<IActionResult> SubirLogo(IFormFile archivo)
    {
        return await GuardarImagenAsync(archivo, "logo-empresa.png", "LogoPath", "LOGO");
    }

    [HttpPost("configuracion/firma")]
    public async Task<IActionResult> SubirFirma(IFormFile archivo)
    {
        return await GuardarImagenAsync(archivo, "firma-empresa.png", "FirmaPath", "FIRMA");
    }

    private async Task<IActionResult> GuardarImagenAsync(IFormFile? archivo, string nombre, string clave, string accion)
    {
        if (archivo == null || archivo.Length == 0) return BadRequest("Sube un archivo");
        if (archivo.Length > 2 * 1024 * 1024) return BadRequest("Maximo 2MB");
        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        if (ext != ".png") return BadRequest("Solo PNG");
        var dir = Path.Combine(_env?.WebRootPath ?? "wwwroot", "uploads");
        Directory.CreateDirectory(dir);
        var ruta = Path.Combine(dir, nombre);
        using (var fs = System.IO.File.Create(ruta))
            await archivo.CopyToAsync(fs);
        var existente = await _db.ConfigValores.FirstOrDefaultAsync(c => c.Clave == clave);
        if (existente == null) _db.ConfigValores.Add(new FiscaBT.Api.Models.ConfigValor { Clave = clave, Valor = "/uploads/" + nombre });
        else existente.Valor = "/uploads/" + nombre;
        AuditarRespaldo("SUBIR_" + accion, "/uploads/" + nombre);
        await _db.SaveChangesAsync();
        return Ok(new { ruta = "/uploads/" + nombre });
    }

    [HttpGet("respaldos/todo-zip")]
    public async Task<IActionResult> TodoZip(int? anio, int? mes)
    {
        var hoy = DateTime.Today;
        int a = anio ?? hoy.Year, m = mes ?? hoy.Month;
        if (m < 1 || m > 12) return BadRequest("Mes invalido");
        var cs = _db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs) ||
            !cs.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El respaldo solo esta disponible con SQLite");
        var respaldo = await FiscaBT.Api.Servicios.RespaldoService.CrearRespaldoAsync(cs, CarpetaRespaldos());
        var facturas = await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.Fecha.Year == a && f.Fecha.Month == m)
            .OrderBy(f => f.Fecha).ToListAsync();
        var gastos = await _db.Gastos.Include(g => g.Proveedor)
            .Where(g => g.Fecha.Year == a && g.Fecha.Month == m)
            .OrderBy(g => g.Fecha).ToListAsync();
        var facturado = facturas.Sum(f => f.Total);
        var totalGastos = gastos.Sum(g => g.Monto);
        var resumen = new List<string[]>
        {
            new[] { "Periodo", $"{a}-{m:D2}" },
            new[] { "Facturado", facturado.ToString("F2") },
            new[] { "Gastos", totalGastos.ToString("F2") },
            new[] { "Utilidad", (facturado - totalGastos).ToString("F2") }
        };
        var filasFac = facturas.Select(f => new[] { f.Folio, f.Fecha.ToString("yyyy-MM-dd"), f.Cliente?.Nombre ?? "", f.Subtotal.ToString("F2"), f.Iva.ToString("F2"), f.Total.ToString("F2"), f.EstadoCobro ?? "" }).ToList();
        var filasGas = gastos.Select(g => new[] { g.Fecha.ToString("yyyy-MM-dd"), g.Proveedor?.Nombre ?? "", g.Concepto, g.Monto.ToString("F2"), g.Categoria ?? "", g.Estado ?? "" }).ToList();
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            var eDb = zip.CreateEntry($"respaldo-{a}-{m:D2}.db");
            using (var es = eDb.Open())
            using (var fs = System.IO.File.OpenRead(respaldo))
                await fs.CopyToAsync(es);
            foreach (var f in facturas)
            {
                var fila = new FiscaBT.Api.Controllers.ExportacionesController.FilaExport(
                    f.Folio, f.Fecha, f.Cliente?.Nombre ?? "", f.Cliente?.Rfc ?? "",
                    f.Subtotal, f.Iva, f.Total, null, null, null, null, "",
                    f.Cliente?.Email ?? "", f.Cliente?.Telefono ?? "",
                    f.FolioFiscal ?? "", f.EstadoCobro ?? "");
                var ePdf = zip.CreateEntry($"pdfs/factura-{f.Folio}.pdf");
                using var ps = ePdf.Open();
                var pdf = FiscaBT.Api.Controllers.ExportacionesController.GenerarPdf(fila);
                await ps.WriteAsync(pdf, 0, pdf.Length);
            }
            var eXls = zip.CreateEntry($"contabilidad-{a}-{m:D2}.xlsx");
            using var xs = eXls.Open();
            var xls = FiscaBT.Api.Controllers.ContabilidadController.GenerarXlsx(resumen, filasFac, filasGas);
            await xs.WriteAsync(xls, 0, xls.Length);
        }
        AuditarRespaldo("EXPORTAR_TODO_ZIP", $"{a}-{m:D2} {facturas.Count} pdfs");
        await _db.SaveChangesAsync();
        return File(ms.ToArray(), "application/zip", $"fiscabt-todo-{a}-{m:D2}.zip");
    }
}