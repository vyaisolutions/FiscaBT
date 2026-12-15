using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Authorize]
public class ProductosCuentasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ProductosCuentasController(FiscaDbContext db) => _db = db;

    [HttpGet("/api/Productos")]
    public async Task<ActionResult> Productos() => Ok(await _db.Productos.ToListAsync());

    [HttpPost("/api/Productos")]
    public async Task<ActionResult> CrearProducto(Producto p) { _db.Productos.Add(p); await _db.SaveChangesAsync(); return Ok(p); }

    [HttpPost("/api/Productos/{id}/ajustar-stock")]
    public async Task<ActionResult> AjustarStock(int id, AjusteDto dto)
    {
        var p = await _db.Productos.FindAsync(id); if (p == null) return NotFound();
        p.Stock += dto.Cantidad;
        _db.AjustesStock.Add(new AjusteStock { ProductoId = id, Cantidad = dto.Cantidad, Motivo = dto.Motivo });
        await _db.SaveChangesAsync(); return Ok(p);
    }

    [HttpGet("/api/Cuentas")]
    public async Task<ActionResult> Cuentas()
    {
        var cuentas = await _db.CuentasBancarias.ToListAsync();
        var movs = await _db.Movimientos.ToListAsync();
        return Ok(cuentas.Select(c => new { c.Id, c.Nombre, c.Banco, c.SaldoInicial, SaldoActual = c.SaldoInicial + movs.Where(m => m.CuentaId == c.Id).Sum(m => m.Monto) }));
    }

    [HttpPost("/api/Cuentas")]
    public async Task<ActionResult> CrearCuenta(CuentaBancaria c) { _db.CuentasBancarias.Add(c); await _db.SaveChangesAsync(); return Ok(c); }

    [HttpGet("/api/Movimientos")]
    public async Task<ActionResult> Movimientos()
    {
        var cuentas = await _db.CuentasBancarias.ToDictionaryAsync(c => c.Id);
        var movs = await _db.Movimientos.OrderByDescending(m => m.Fecha).ToListAsync();
        return Ok(movs.Select(m => new { m.Id, m.Fecha, m.Descripcion, m.Monto, Cuenta = cuentas.TryGetValue(m.CuentaId, out var c) ? c.Nombre : "", SaldoActual = cuentas.TryGetValue(m.CuentaId, out var cc) ? cc.SaldoInicial : 0m }));
    }
}

public record AjusteDto(int Cantidad, string Motivo);
