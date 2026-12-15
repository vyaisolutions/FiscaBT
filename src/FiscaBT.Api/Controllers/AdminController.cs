using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public AdminController(FiscaDbContext db) => _db = db;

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

    [HttpPut("empresa")]
    public async Task<IActionResult> GuardarEmpresa(FiscaBT.Api.Models.Empresa datos)
    {
        var e = await _db.Empresas.FirstOrDefaultAsync();
        if (e == null) { e = new FiscaBT.Api.Models.Empresa(); _db.Empresas.Add(e); }
        e.Nombre = datos.Nombre; e.Rfc = datos.Rfc; e.Direccion = datos.Direccion; e.Telefono = datos.Telefono; e.Email = datos.Email;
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
        if (u.Rol != "Operador") return BadRequest("Solo se puede desactivar un Operador");
        u.Activo = false;
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "DESACTIVAR_OPERADOR",
            Detalle = u.Email,
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { u.Id, u.Email, u.Rol, u.Activo });
    }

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
            .Select(a => new { Fecha = a.Cuando, Usuario = a.Quien, a.Accion, a.Detalle })
            .ToListAsync();
        return Ok(rows);
    }

    [HttpPost("borrar-datos-prueba")]
    public async Task<IActionResult> BorrarDatosPrueba()
    {
        var clientes = await _db.Clientes
            .Where(c => c.Nombre.Contains("Demo") || c.Nombre.Contains("Prueba") || c.Nombre.Contains("Test") ||
                        c.Nombre.Contains("demo") || c.Nombre.Contains("prueba") || c.Nombre.Contains("test"))
            .ToListAsync();
        var ids = clientes.Select(c => c.Id).ToList();
        var facturas = await _db.Facturas.Where(f => ids.Contains(f.ClienteId)).ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        _db.Comisiones.RemoveRange(await _db.Comisiones.Where(c => facturaIds.Contains(c.FacturaId)).ToListAsync());
        _db.Antifraude.RemoveRange(await _db.Antifraude.Where(a => facturaIds.Contains(a.FacturaId)).ToListAsync());
        _db.Conciliacion.RemoveRange(await _db.Conciliacion.Where(c => c.FacturaId != null && facturaIds.Contains(c.FacturaId.Value)).ToListAsync());
        _db.Facturas.RemoveRange(facturas);
        _db.Clientes.RemoveRange(clientes);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin",
            Accion = "BORRAR_DATOS_PRUEBA",
            Detalle = $"Clientes borrados: {clientes.Count}, Facturas borradas: {facturas.Count}",
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { clientesBorrados = clientes.Count, facturasBorradas = facturas.Count });
    }

    [HttpGet("backup-db")]
    public async Task<IActionResult> BackupDb()
    {
        var connectionString = _db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString) ||
            !connectionString.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El respaldo solo está disponible con SQLite");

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
}
