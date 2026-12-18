using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AntifraudeController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public AntifraudeController(FiscaDbContext db) => _db = db;

    [HttpPost("evaluar")]
    public async Task<ActionResult> Evaluar(EvaluarAntifraudeDto dto)
    {
        var factura = await _db.Facturas.Include(f => f.Cliente).FirstOrDefaultAsync(f => f.Id == dto.FacturaId);
        if (factura == null) return NotFound("Factura no existe");

        var existente = await _db.Antifraude.FirstOrDefaultAsync(a => a.FacturaId == dto.FacturaId);
        if (existente != null) return Ok(existente);

        var ahora = DateTime.UtcNow;
        var desde = factura.Fecha.AddHours(-1);
        var enUltimaHora = await _db.Facturas.CountAsync(f =>
            f.ClienteId == factura.ClienteId && f.Fecha >= desde && f.Fecha <= factura.Fecha);
        var folioDuplicado = await _db.Facturas.AnyAsync(f =>
            f.Id != factura.Id && f.ClienteId == factura.ClienteId && f.Folio == factura.Folio);

        var r = AntifraudeService.Evaluar(new DatosEvaluacion(
            factura.Total,
            factura.Cliente?.CreadoEn ?? ahora,
            ahora,
            enUltimaHora,
            folioDuplicado));

        var evaluacion = new Antifraude
        {
            FacturaId = factura.Id,
            Score = r.Score,
            ReglasDisparadas = r.Reglas.Count > 0 ? string.Join(", ", r.Reglas) : "Ninguna",
            Decision = r.Decision,
            Bloqueada = r.Bloqueada,
            Fecha = ahora
        };
        if (r.Bloqueada) factura.Status = "Bloqueada";
        _db.Antifraude.Add(evaluacion);
        _db.Auditoria.Add(new Auditoria
        {
            Quien = User?.FindFirst(ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "ANTIFRAUDE_EVALUAR",
            Detalle = $"Factura {factura.Id} Score {r.Score} {r.Decision}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = ahora
        });
        await _db.SaveChangesAsync();
        return Ok(evaluacion);
    }

    [HttpGet("por-factura/{id}")]
    public async Task<ActionResult> PorFactura(int id)
    {
        var a = await _db.Antifraude.FirstOrDefaultAsync(x => x.FacturaId == id);
        if (a == null) return NotFound("Sin evaluación antifraude");
        return Ok(a);
    }
}

public record EvaluarAntifraudeDto(int FacturaId);
