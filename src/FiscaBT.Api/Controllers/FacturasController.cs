using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Authorization;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FacturasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public FacturasController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Factura>>> Get(string? buscar, DateTime? desde, DateTime? hasta, string? decision)
    {
        var q = _db.Facturas.Include(f => f.Cliente).AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            q = q.Where(f => f.Folio.Contains(term) || (f.Cliente != null && f.Cliente.Nombre.Contains(term)));
        }
        if (desde.HasValue)
            q = q.Where(f => f.Fecha >= desde.Value);
        if (hasta.HasValue)
            q = q.Where(f => f.Fecha < hasta.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(decision))
        {
            var d = decision.Trim().ToUpperInvariant();
            q = q.Where(f => _db.Antifraude.Any(a => a.FacturaId == f.Id && a.Decision == d));
        }
        return await q.OrderByDescending(f => f.Fecha).ToListAsync();
    }

    [HttpGet("por-cliente/{clienteId}")]
    public async Task<ActionResult<List<Factura>>> GetByCliente(int clienteId)
        => await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.ClienteId == clienteId).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<Factura>> Post(Factura factura)
    {
        if (factura.Subtotal <= 0)
            return BadRequest("El Subtotal debe ser mayor a 0");
        if (!await _db.Clientes.AnyAsync(c => c.Id == factura.ClienteId))
            return BadRequest("El ClienteId no existe");
        (factura.Iva, factura.Total) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularFactura(factura.Subtotal);
        _db.Facturas.Add(factura);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = factura.Id }, factura);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Factura>> Get(int id)
    {
        var factura = await _db.Facturas.Include(f => f.Cliente)
            .FirstOrDefaultAsync(f => f.Id == id);
        if (factura == null) return NotFound();
        return factura;
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Put(int id, Factura factura)
    {
        if (id != factura.Id) return BadRequest();
        if (factura.Subtotal <= 0)
            return BadRequest("El Subtotal debe ser mayor a 0");
        if (!await _db.Clientes.AnyAsync(c => c.Id == factura.ClienteId))
            return BadRequest("El ClienteId no existe");
        var existing = await _db.Facturas.FindAsync(id);
        if (existing == null) return NotFound();
        existing.ClienteId = factura.ClienteId;
        existing.Folio = factura.Folio;
        existing.Subtotal = factura.Subtotal;
        existing.Fecha = factura.Fecha;
        existing.Status = factura.Status;
        (existing.Iva, existing.Total) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularFactura(existing.Subtotal);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var factura = await _db.Facturas.FindAsync(id);
        if (factura == null) return NotFound();
        _db.Facturas.Remove(factura);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
