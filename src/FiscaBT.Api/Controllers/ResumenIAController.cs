using FiscaBT.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class ResumenIAController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ResumenIAController(FiscaDbContext db) => _db = db;

    [HttpPost("generar")]
    public async Task<ActionResult> Generar([FromBody] MesDto datos)
    {
        if (datos.Mes < 1 || datos.Mes > 12) return BadRequest("Mes invalido");
        var texto = await FiscaBT.Api.Servicios.ResumenIAService.GenerarAsync(_db, datos.Anio, datos.Mes);
        var existente = await _db.ResumenesIA.FirstOrDefaultAsync(r => r.Anio == datos.Anio && r.Mes == datos.Mes);
        if (existente == null)
        {
            existente = new FiscaBT.Api.Models.ResumenIA { Anio = datos.Anio, Mes = datos.Mes, Texto = texto };
            _db.ResumenesIA.Add(existente);
        }
        else
        {
            existente.Texto = texto;
            existente.CreadoEn = DateTime.UtcNow;
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "RESUMEN_IA",
            Detalle = $"{datos.Anio}-{datos.Mes:D2}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { id = existente.Id, anio = datos.Anio, mes = datos.Mes, texto });
    }

    [HttpGet]
    public async Task<ActionResult> Ultimo(int? anio, int? mes)
    {
        var hoy = DateTime.Today;
        int a = anio ?? hoy.Year, m = mes ?? hoy.Month;
        var r = await _db.ResumenesIA
            .Where(x => x.Anio == a && x.Mes == m)
            .OrderByDescending(x => x.CreadoEn).FirstOrDefaultAsync();
        if (r == null) return Ok(new { existe = false });
        return Ok(new { existe = true, id = r.Id, anio = r.Anio, mes = r.Mes, texto = r.Texto, creadoEn = r.CreadoEn });
    }

    [HttpGet("{id}/pdf")]
    public async Task<IActionResult> Pdf(int id)
    {
        var r = await _db.ResumenesIA.FindAsync(id);
        if (r == null) return NotFound();
        var lineas = new List<string> { "[ FiscaBT ]", $"Resumen del mes {r.Anio}-{r.Mes:D2}" };
        lineas.AddRange((r.Texto ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return File(ExportacionesController.GenerarPdfSimple(lineas.ToArray()),
            "application/pdf", $"resumen-{r.Anio}-{r.Mes:D2}.pdf");
    }

    public record MesDto(int Anio, int Mes);
}
