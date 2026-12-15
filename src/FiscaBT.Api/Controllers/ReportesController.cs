using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReportesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ReportesController(FiscaDbContext db) => _db = db;

    [HttpGet("total-por-cliente")]
    public async Task<ActionResult> TotalPorCliente()
    {
        var rows = await _db.Clientes
            .GroupJoin(_db.Facturas,
                c => c.Id,
                f => f.ClienteId,
                (c, facturas) => new
                {
                    ClienteId = c.Id,
                    c.Nombre,
                    TotalFacturas = facturas.Count(),
                    TotalFacturado = facturas.Sum(f => (decimal?)f.Total) ?? 0m,
                    TotalIva = facturas.Sum(f => (decimal?)f.Iva) ?? 0m
                })
            .OrderByDescending(x => x.TotalFacturado)
            .ToListAsync();
        var result = rows.Select(x => new TotalPorClienteDto(x.ClienteId, x.Nombre, x.TotalFacturas, x.TotalFacturado, x.TotalIva)).ToList();
        return Ok(result);
    }

    [HttpGet("total-por-mes")]
    public async Task<ActionResult> TotalPorMes(int? anio)
    {
        var year = anio ?? DateTime.UtcNow.Year;
        var rows = await _db.Facturas
            .Where(f => f.Fecha.Year == year)
            .GroupBy(f => new { f.Fecha.Year, f.Fecha.Month })
            .Select(g => new
            {
                Anio = g.Key.Year,
                Mes = g.Key.Month,
                TotalFacturas = g.Count(),
                TotalFacturado = g.Sum(f => f.Total)
            })
            .OrderBy(x => x.Mes)
            .ToListAsync();
        var result = rows.Select(x => new TotalPorMesDto(x.Anio, x.Mes, x.TotalFacturas, x.TotalFacturado)).ToList();
        return Ok(result);
    }

    [HttpGet("resumen")]
    public async Task<ActionResult> Resumen()
    {
        var totalClientes = await _db.Clientes.CountAsync();
        var totalFacturas = await _db.Facturas.CountAsync();
        var totalFacturado = await _db.Facturas.SumAsync(f => (decimal?)f.Total) ?? 0m;
        var totalIva = await _db.Facturas.SumAsync(f => (decimal?)f.Iva) ?? 0m;
        var promedio = totalFacturas > 0 ? totalFacturado / totalFacturas : 0m;
        return Ok(new ResumenDto(totalClientes, totalFacturas, totalFacturado, totalIva, promedio));
    }
}

public record TotalPorClienteDto(int ClienteId, string Nombre, int TotalFacturas, decimal TotalFacturado, decimal TotalIva);
public record TotalPorMesDto(int Anio, int Mes, int TotalFacturas, decimal TotalFacturado);
public record ResumenDto(int TotalClientes, int TotalFacturas, decimal TotalFacturado, decimal TotalIva, decimal PromedioFactura);
