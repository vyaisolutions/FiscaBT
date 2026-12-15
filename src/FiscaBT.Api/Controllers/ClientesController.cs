using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Authorization;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClientesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ClientesController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Cliente>>> Get(string? buscar)
    {
        var q = _db.Clientes.AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            q = q.Where(c => c.Nombre.Contains(term) || c.Rfc.Contains(term));
        }
        return await q.ToListAsync();
    }

    [HttpGet("{id}/historial")]
    public async Task<ActionResult> Historial(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        var facturas = await _db.Facturas
            .Where(f => f.ClienteId == id)
            .OrderByDescending(f => f.Fecha)
            .ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones
            .Where(c => facturaIds.Contains(c.FacturaId))
            .ToDictionaryAsync(c => c.FacturaId);
        var items = facturas.Select(f => new
        {
            f.Id,
            f.Folio,
            f.Fecha,
            f.Subtotal,
            f.Iva,
            f.Total,
            Neto = comisiones.TryGetValue(f.Id, out var com) ? com.NetoComercio : 0m
        }).ToList();
        return Ok(new
        {
            Cliente = new { cliente.Id, cliente.Nombre, cliente.Rfc, cliente.Email },
            Facturas = items,
            TotalFacturado = facturas.Sum(f => f.Total),
            TotalNetoRecibido = comisiones.Values.Sum(c => c.NetoComercio),
            CantidadFacturas = facturas.Count,
            UltimaFactura = items.FirstOrDefault()
        });
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Cliente>> Get(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        return cliente;
    }

    private string? ValidarCliente(Cliente c)
    {
        var rfc = (c.Rfc ?? "").Trim();
        if (rfc.Length != 12 && rfc.Length != 13) return "El RFC debe tener 12 o 13 caracteres";
        try { _ = new System.Net.Mail.MailAddress(c.Email ?? ""); }
        catch { return "El email no tiene formato válido"; }
        if (string.IsNullOrWhiteSpace(c.Email) || !c.Email.Contains("@")) return "El email no tiene formato válido";
        return null;
    }

    [HttpPost]
    public async Task<ActionResult<Cliente>> Post(Cliente cliente)
    {
        if (ValidarCliente(cliente) is string error) return BadRequest(error);
        _db.Clientes.Add(cliente);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "CREAR_CLIENTE",
            Detalle = $"Cliente {cliente.Nombre} {cliente.Rfc}",
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = cliente.Id }, cliente);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Put(int id, Cliente cliente)
    {
        if (id != cliente.Id) return BadRequest();
        if (ValidarCliente(cliente) is string error) return BadRequest(error);
        var existing = await _db.Clientes.FindAsync(id);
        if (existing == null) return NotFound();
        existing.Nombre = cliente.Nombre;
        existing.Rfc = cliente.Rfc;
        existing.Email = cliente.Email;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        _db.Clientes.Remove(cliente);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
