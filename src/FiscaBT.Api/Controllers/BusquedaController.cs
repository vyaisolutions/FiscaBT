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
        if (string.IsNullOrWhiteSpace(q)) return Ok(new { clientes = Array.Empty<object>(), facturas = Array.Empty<object>(), cotizaciones = Array.Empty<object>(), pagos = Array.Empty<object>(), notas = Array.Empty<object>() });
        var t = q.Trim();
        var clientes = await _db.Clientes.Where(c => c.Nombre.Contains(t) || c.Rfc.Contains(t) || c.Email.Contains(t)).Take(10)
            .Select(c => new { c.Id, c.Nombre, c.Rfc }).ToListAsync();
        var facturas = await _db.Facturas.Include(f => f.Cliente).Where(f => f.Folio.Contains(t) || (f.Cliente != null && f.Cliente.Nombre.Contains(t))).Take(10)
            .Select(f => new { f.Id, f.Folio, Cliente = f.Cliente != null ? f.Cliente.Nombre : "", f.Total }).ToListAsync();
        var cotizaciones = await _db.Cotizaciones.Include(c => c.Cliente).Where(c => c.Folio.Contains(t) || (c.Cliente != null && c.Cliente.Nombre.Contains(t))).Take(10)
            .Select(c => new { c.Id, c.Folio, Cliente = c.Cliente != null ? c.Cliente.Nombre : "", c.Total, c.Estado }).ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        var clienteIds = clientes.Select(c => c.Id).ToList();
        var pagos = await _db.Abonos.Where(a => facturaIds.Contains(a.FacturaId)).Take(20)
            .Select(a => new { a.FacturaId, a.Monto, a.Metodo }).ToListAsync();
        var notas = await _db.Comentarios.Where(c => (c.EntidadTipo == "Cliente" && clienteIds.Contains(c.EntidadId)) || (c.EntidadTipo == "Factura" && facturaIds.Contains(c.EntidadId))).Take(20)
            .Select(c => new { c.EntidadTipo, c.EntidadId, c.Texto, c.Usuario }).ToListAsync();
        return Ok(new { clientes, facturas, cotizaciones, pagos, notas });
    }
}
