using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ComisionesController : ControllerBase
{
    private readonly FiscaDbContext _context;
    public ComisionesController(FiscaDbContext context) => _context = context;
    [HttpPost("calcular")]
    public async Task<IActionResult> Calcular([FromBody] CalcularComisionDto dto)
    {
        var factura = await _context.Facturas.FindAsync(dto.FacturaId);
        if (factura == null) return NotFound("Factura no existe");

        var existente = await _context.Comisiones.FirstOrDefaultAsync(c => c.FacturaId == dto.FacturaId);
        if (existente != null) return Ok(existente);

        var (monto, iva, neto) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularComision(factura.Total);

        var comision = new Comision
        {
            FacturaId = factura.Id,
            TotalFactura = factura.Total,
            PorcentajeMdr = FiscaBT.Api.Servicios.CalculosFinancieros.TasaMdr,
            MontoComision = monto,
            IvaComision = iva,
            NetoComercio = neto
        };

        _context.Comisiones.Add(comision);
        await _context.SaveChangesAsync();
        return Ok(comision);
    }

    [HttpGet("por-factura/{facturaId}")]
    public async Task<IActionResult> PorFactura(int facturaId)
    {
        var c = await _context.Comisiones.FirstOrDefaultAsync(x => x.FacturaId == facturaId);
        if (c == null) return NotFound("Sin comisión calculada");
        return Ok(c);
    }

    public class CalcularComisionDto { public int FacturaId { get; set; } }
}