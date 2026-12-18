using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Authorize]
public class ExtrasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    private readonly IWebHostEnvironment _env;
    public ExtrasController(FiscaDbContext db, IWebHostEnvironment env) { _db = db; _env = env; }

    [HttpGet("/api/Notificaciones")]
    public async Task<ActionResult> Notificaciones()
    {
        var ahora = DateTime.UtcNow;
        var existentes = await _db.Notificaciones.Where(n => !n.Leida).Select(n => n.Mensaje).ToListAsync();
        Task Add(string tipo, string mensaje)
        {
            if (!existentes.Contains(mensaje))
            {
                _db.Notificaciones.Add(new Notificacion { Tipo = tipo, Mensaje = mensaje });
                existentes.Add(mensaje);
            }
            return Task.CompletedTask;
        }
        var porVencer = await _db.Facturas.Where(f => f.FechaVencimiento != null && f.FechaVencimiento >= ahora.Date && f.FechaVencimiento <= ahora.Date.AddDays(3) && f.EstadoCobro != "Pagada").ToListAsync();
        foreach (var f in porVencer) await Add("VENCIMIENTO", $"Factura {f.Folio} por vencer en 3 dias");
        foreach (var p in await _db.Productos.Where(p => p.Stock <= p.StockMinimo).ToListAsync()) await Add("STOCK", $"Stock bajo: {p.Nombre} ({p.Stock})");
        foreach (var g in await _db.Gastos.Where(g => g.Estado == "Pendiente").ToListAsync()) await Add("GASTO", $"Gasto pendiente: {g.Concepto} {g.Monto}");
        await _db.SaveChangesAsync();
        return Ok(await _db.Notificaciones.OrderByDescending(n => n.Fecha).ToListAsync());
    }

    [HttpPost("/api/Notificaciones/marcar-leidas")]
    public async Task<IActionResult> MarcarLeidas()
    {
        var n = await _db.Notificaciones.Where(x => !x.Leida).ToListAsync();
        foreach (var x in n) x.Leida = true;
        await _db.SaveChangesAsync();
        return Ok(new { marcadas = n.Count });
    }

    [HttpGet("/api/Archivos/{tipo}/{id}")]
    public async Task<ActionResult> Archivos(string tipo, int id) => Ok(await _db.ArchivosAdjuntos.Where(a => a.EntidadTipo == tipo && a.EntidadId == id).ToListAsync());

    [HttpPost("/api/Archivos/{tipo}/{id}")]
    public async Task<ActionResult> Subir(string tipo, int id, IFormFile archivo)
    {
        if (archivo == null || archivo.Length == 0) return BadRequest("Sube un archivo");
        if (archivo.Length > 5 * 1024 * 1024) return BadRequest("Máximo 5MB");
        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        if (ext is not (".xml" or ".pdf")) return BadRequest("Solo .xml y .pdf");
        var dir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(dir);
        var nombre = $"{Guid.NewGuid():N}{ext}";
        using (var fs = System.IO.File.Create(Path.Combine(dir, nombre)))
            await archivo.CopyToAsync(fs);
        var item = new ArchivoAdjunto { EntidadTipo = tipo, EntidadId = id, NombreArchivo = archivo.FileName, Ruta = "/uploads/" + nombre };
        _db.ArchivosAdjuntos.Add(item);
        await _db.SaveChangesAsync();
        return Ok(item);
    }

    [HttpGet("/api/Archivos/descargar/{id}")]
    public async Task<IActionResult> Descargar(int id)
    {
        var a = await _db.ArchivosAdjuntos.FindAsync(id); if (a == null) return NotFound();
        var path = Path.Combine(_env.WebRootPath, a.Ruta.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", a.NombreArchivo);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("/api/Archivos/{id}")]
    public async Task<IActionResult> EliminarArchivo(int id)
    {
        var a = await _db.ArchivosAdjuntos.FindAsync(id); if (a == null) return NotFound();
        _db.ArchivosAdjuntos.Remove(a); await _db.SaveChangesAsync(); return NoContent();
    }

    [HttpGet("/api/Comentarios")]
    public async Task<ActionResult> Comentarios(string tipo, int id) =>
        Ok(await _db.Comentarios.Where(c => c.EntidadTipo == tipo && c.EntidadId == id).OrderByDescending(c => c.Fecha).ToListAsync());

    [HttpPost("/api/Comentarios")]
    public async Task<ActionResult> CrearComentario(ComentarioDto dto)
    {
        var c = new Comentario { EntidadTipo = dto.Tipo, EntidadId = dto.EntidadId, Texto = dto.Texto, Usuario = User?.FindFirst(ClaimTypes.Email)?.Value ?? "usuario" };
        _db.Comentarios.Add(c); await _db.SaveChangesAsync(); return Ok(c);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("/api/Comentarios/{id}")]
    public async Task<IActionResult> BorrarComentario(int id)
    {
        var c = await _db.Comentarios.FindAsync(id); if (c == null) return NotFound();
        _db.Comentarios.Remove(c); await _db.SaveChangesAsync(); return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("/api/Admin/api-keys")]
    public async Task<ActionResult> ApiKeys() => Ok(await _db.ApiKeys.Select(k => new { k.Id, k.Nombre, k.FechaCreacion, k.Activa }).ToListAsync());

    [Authorize(Roles = "Admin")]
    [HttpPost("/api/Admin/api-keys")]
    public async Task<ActionResult> CrearApiKey(ApiKeyDto dto)
    {
        var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var key = new ApiKey { Nombre = dto.Nombre, ClaveHash = Hash(plain) };
        _db.ApiKeys.Add(key); await _db.SaveChangesAsync();
        return Ok(new { key.Id, key.Nombre, apiKey = plain });
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("/api/Admin/webhooks")]
    public async Task<ActionResult> Webhooks() => Ok(await _db.Webhooks.ToListAsync());

    [Authorize(Roles = "Admin")]
    [HttpPost("/api/Admin/webhooks")]
    public async Task<ActionResult> CrearWebhook(WebhookDto dto)
    {
        var w = new Webhook { Url = dto.Url, Evento = string.IsNullOrWhiteSpace(dto.Evento) ? "factura.creada" : dto.Evento };
        _db.Webhooks.Add(w); await _db.SaveChangesAsync(); return Ok(w);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("/api/Admin/empresas")]
    public async Task<ActionResult> Empresas() => Ok(await _db.Empresas.ToListAsync());

    private static string Hash(string v) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(v)));
}

public record ComentarioDto(string Tipo, int EntidadId, string Texto);
public record ApiKeyDto(string Nombre);
public record WebhookDto(string Url, string? Evento);
