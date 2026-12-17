using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificacionesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public NotificacionesController(FiscaDbContext db) => _db = db;

    [HttpGet("alertas")]
    public async Task<ActionResult> Alertas()
    {
        var alertas = new List<object>();
        var ahora = DateTime.UtcNow;

        var enRevision = await _db.Antifraude
            .Where(a => a.Decision == "REVISION")
            .Join(_db.Facturas, a => a.FacturaId, f => f.Id, (a, f) => new { f.Folio, a.Score, a.Fecha })
            .ToListAsync();
        foreach (var x in enRevision)
            alertas.Add(new { tipo = "REVISION", mensaje = $"Factura {x.Folio} en REVISION (score {x.Score})", fecha = x.Fecha });

        var clientesNuevos = await _db.Clientes
            .Where(c => c.CreadoEn >= ahora.AddDays(-7))
            .ToListAsync();
        foreach (var c in clientesNuevos)
            alertas.Add(new { tipo = "CLIENTE_NUEVO", mensaje = $"Cliente nuevo: {c.Nombre}", fecha = c.CreadoEn });

        var scoreAlto = await _db.Antifraude
            .Where(a => a.Score > 70)
            .Join(_db.Facturas, a => a.FacturaId, f => f.Id, (a, f) => new { f.Folio, a.Score, a.Fecha })
            .ToListAsync();
        foreach (var x in scoreAlto)
            alertas.Add(new { tipo = "SCORE_ALTO", mensaje = $"Factura {x.Folio} con score antifraude {x.Score} (mayor a 70)", fecha = x.Fecha });

        var pagosLink = await _db.Auditoria
            .Where(a => a.Accion == "PAGO_LINK" && a.Cuando >= ahora.AddDays(-7))
            .OrderByDescending(a => a.Cuando).Take(10).ToListAsync();
        foreach (var x in pagosLink)
            alertas.Add(new { tipo = "PAGO_LINK", mensaje = $"Pago marcado desde link: {x.Detalle}", fecha = x.Cuando });

        return Ok(new { total = alertas.Count, alertas });
    }
}
