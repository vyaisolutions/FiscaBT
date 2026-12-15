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
    public async Task<ActionResult<List<Factura>>> Get()
        => await _db.Facturas.Include(f => f.Cliente).ToListAsync();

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
        factura.Iva = factura.Subtotal * 0.16m;
        factura.Total = factura.Subtotal + factura.Iva;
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
        existing.Iva = existing.Subtotal * 0.16m;
        existing.Total = existing.Subtotal + existing.Iva;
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
