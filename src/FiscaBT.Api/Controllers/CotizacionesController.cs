using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CotizacionesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public CotizacionesController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult> Get(string? buscar, string? estado)
    {
        var q = _db.Cotizaciones.Include(c => c.Cliente).AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim();
            q = q.Where(c => c.Folio.Contains(t) || (c.Cliente != null && c.Cliente.Nombre.Contains(t)));
        }
        if (!string.IsNullOrWhiteSpace(estado))
            q = q.Where(c => c.Estado == estado);
        return Ok(await q.OrderByDescending(c => c.Fecha).ToListAsync());
    }

    [HttpPost]
    public async Task<ActionResult> Post(Cotizacion cotizacion)
    {
        if (cotizacion.Subtotal <= 0) return BadRequest("El Subtotal debe ser mayor a 0");
        if (!await _db.Clientes.AnyAsync(c => c.Id == cotizacion.ClienteId)) return BadRequest("El ClienteId no existe");
        (cotizacion.Iva, cotizacion.Total) = CalculosFinancieros.CalcularFactura(cotizacion.Subtotal);
        if (string.IsNullOrWhiteSpace(cotizacion.Estado)) cotizacion.Estado = "Pendiente";
        _db.Cotizaciones.Add(cotizacion);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = cotizacion.Id }, cotizacion);
    }

    [HttpPost("{id}/convertir-a-factura")]
    public async Task<ActionResult> ConvertirAFactura(int id)
    {
        var c = await _db.Cotizaciones.FindAsync(id);
        if (c == null) return NotFound();
        var folio = c.Folio;
        if (await _db.Facturas.AnyAsync(f => f.ClienteId == c.ClienteId && f.Folio == folio))
            folio = folio + "-F";
        var factura = new Factura
        {
            ClienteId = c.ClienteId,
            Folio = folio,
            Descripcion = c.Descripcion,
            Subtotal = c.Subtotal,
            Iva = c.Iva,
            Total = c.Total,
            Fecha = DateTime.UtcNow
        };
        _db.Facturas.Add(factura);
        c.Estado = "Aceptada";
        await _db.SaveChangesAsync();
        return Ok(new { factura, cotizacion = c });
    }
}
