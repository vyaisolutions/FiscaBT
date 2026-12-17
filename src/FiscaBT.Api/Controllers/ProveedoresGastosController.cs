using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Authorize]
public class ProveedoresGastosController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ProveedoresGastosController(FiscaDbContext db) => _db = db;

    [HttpGet("/api/Proveedores")]
    public async Task<ActionResult> Proveedores() => Ok(await _db.Proveedores.ToListAsync());

    [HttpPost("/api/Proveedores")]
    public async Task<ActionResult> CrearProveedor(Proveedor p) { _db.Proveedores.Add(p); await _db.SaveChangesAsync(); return Ok(p); }

    [HttpPut("/api/Proveedores/{id}")]
    public async Task<IActionResult> EditarProveedor(int id, Proveedor p)
    {
        var e = await _db.Proveedores.FindAsync(id); if (e == null) return NotFound();
        e.Nombre = p.Nombre; e.Rfc = p.Rfc; e.Email = p.Email; e.Telefono = p.Telefono;
        await _db.SaveChangesAsync(); return NoContent();
    }

    [HttpGet("/api/Gastos")]
    public async Task<ActionResult> Gastos(string? estado, int? empresaId = null)
    {
        var q = _db.Gastos.Include(g => g.Proveedor).AsQueryable();
        if (!string.IsNullOrWhiteSpace(estado)) q = q.Where(g => g.Estado == estado);
        if (empresaId.HasValue) q = q.Where(g => g.EmpresaId == empresaId.Value);
        return Ok(await q.OrderByDescending(g => g.Fecha).ToListAsync());
    }

    [HttpPost("/api/Gastos")]
    public async Task<ActionResult> CrearGasto(Gasto g)
    {
        if (g.ProveedorId <= 0) return BadRequest("Falta seleccionar Proveedor");
        if (!await _db.Proveedores.AnyAsync(p => p.Id == g.ProveedorId)) return BadRequest("Falta seleccionar Proveedor");
        if (string.IsNullOrWhiteSpace(g.Concepto)) return BadRequest("Falta Concepto");
        if (g.Monto <= 0) return BadRequest("Falta Monto");
        var categoria = FiscaBT.Api.Controllers.ContabilidadController.NormalizarCategoria(g.Categoria);
        if (string.IsNullOrEmpty(categoria)) return BadRequest("Categoria invalida, usa: Renta, Luz, Internet, Gasolina, Material u Otros");
        g.Categoria = categoria;
        if (string.IsNullOrWhiteSpace(g.Estado)) g.Estado = "Pendiente";
        _db.Gastos.Add(g); await _db.SaveChangesAsync(); return Ok(g);
    }

    [HttpPost("/api/Gastos/{id}/marcar-pagado")]
    public async Task<ActionResult> MarcarPagado(int id, MarcarGastoDto dto)
    {
        var g = await _db.Gastos.FindAsync(id); if (g == null) return NotFound();
        g.Estado = "Pagado";
        if (dto.CuentaId.HasValue)
        {
            g.CuentaId = dto.CuentaId;
            _db.Movimientos.Add(new Movimiento { CuentaId = dto.CuentaId.Value, Descripcion = $"Gasto {g.Concepto}", Monto = -g.Monto });
        }
        await _db.SaveChangesAsync(); return Ok(g);
    }
}

public record MarcarGastoDto(int? CuentaId);
