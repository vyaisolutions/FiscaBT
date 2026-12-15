using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FacturasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public FacturasController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Factura>>> Get()
        => await _db.Facturas.Include(f => f.Cliente).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<Factura>> Post(Factura factura)
    {
        factura.Iva = factura.Subtotal * 0.16m;
        factura.Total = factura.Subtotal + factura.Iva;
        _db.Facturas.Add(factura);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = factura.Id }, factura);
    }
}