using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BusquedaController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public BusquedaController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult> Get(string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return Ok(new { clientes = Array.Empty<object>(), facturas = Array.Empty<object>(), cotizaciones = Array.Empty<object>() });
        var t = q.Trim();
        var clientes = await _db.Clientes.Where(c => c.Nombre.Contains(t) || c.Rfc.Contains(t) || c.Email.Contains(t)).Take(10)
            .Select(c => new { c.Id, c.Nombre, c.Rfc }).ToListAsync();
        var facturas = await _db.Facturas.Include(f => f.Cliente).Where(f => f.Folio.Contains(t) || (f.Cliente != null && f.Cliente.Nombre.Contains(t))).Take(10)
            .Select(f => new { f.Id, f.Folio, Cliente = f.Cliente != null ? f.Cliente.Nombre : "", f.Total }).ToListAsync();
        var cotizaciones = await _db.Cotizaciones.Include(c => c.Cliente).Where(c => c.Folio.Contains(t) || (c.Cliente != null && c.Cliente.Nombre.Contains(t))).Take(10)
            .Select(c => new { c.Id, c.Folio, Cliente = c.Cliente != null ? c.Cliente.Nombre : "", c.Total, c.Estado }).ToListAsync();
        return Ok(new { clientes, facturas, cotizaciones });
    }
}
