using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Authorize]
public class PagosNotasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public PagosNotasController(FiscaDbContext db) => _db = db;

    [HttpGet("/api/Facturas/{id}/abonos")]
    public async Task<ActionResult> Abonos(int id)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        var abonos = await _db.Abonos.Where(a => a.FacturaId == id).OrderBy(a => a.Fecha).ToListAsync();
        var abonado = abonos.Sum(a => a.Monto);
        return Ok(new { facturaId = id, total = f.Total, abonado, saldoPendiente = Math.Max(0m, f.Total - abonado), estadoCobro = f.EstadoCobro, abonos });
    }

    [HttpPost("/api/Facturas/{id}/abonos")]
    public async Task<ActionResult> RegistrarAbono(int id, AbonoDto dto)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        if (dto.Monto <= 0) return BadRequest("El monto debe ser mayor a 0");
        var abonadoPrevio = (decimal)await _db.Abonos.Where(a => a.FacturaId == id).SumAsync(a => (double)a.Monto);
        if (abonadoPrevio + dto.Monto > f.Total) return BadRequest("El pago supera el saldo pendiente");
        var abono = new Abono { FacturaId = id, Monto = dto.Monto, Fecha = dto.Fecha ?? DateTime.UtcNow, Metodo = string.IsNullOrWhiteSpace(dto.Metodo) ? "Efectivo" : dto.Metodo };
        _db.Abonos.Add(abono);
        if (dto.CuentaId.HasValue)
            _db.Movimientos.Add(new Movimiento { CuentaId = dto.CuentaId.Value, Descripcion = $"Abono factura {f.Folio}", Monto = dto.Monto });
        await _db.SaveChangesAsync();
        var abonado = (decimal)await _db.Abonos.Where(a => a.FacturaId == id).SumAsync(a => (double)a.Monto);
        if (abonado >= f.Total)
        {
            f.EstadoCobro = "Pagada";
            f.Status = "Pagada";
            f.FechaPago = DateTime.UtcNow;
        }
        else if (abonado > 0) f.EstadoCobro = "Parcial";
        await _db.SaveChangesAsync();
        return Ok(new { abono, abonado, saldoPendiente = Math.Max(0m, f.Total - abonado), estadoCobro = f.EstadoCobro });
    }

    [HttpGet("/api/Facturas/{id}/notas-credito")]
    public async Task<ActionResult> Notas(int id) => Ok(await _db.NotasCredito.Where(n => n.FacturaId == id).ToListAsync());

    [HttpPost("/api/Facturas/{id}/notas-credito")]
    public async Task<ActionResult> CrearNota(int id, NotaDto dto)
    {
        if (!await _db.Facturas.AnyAsync(f => f.Id == id)) return NotFound();
        var nota = new NotaCredito { FacturaId = id, Monto = dto.Monto, Motivo = dto.Motivo };
        _db.NotasCredito.Add(nota);
        await _db.SaveChangesAsync();
        return Ok(nota);
    }
}

public record AbonoDto(decimal Monto, DateTime? Fecha, string? Metodo, int? CuentaId = null);
public record NotaDto(decimal Monto, string Motivo);
