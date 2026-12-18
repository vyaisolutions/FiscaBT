using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FiscaBT.Api.Data;
using FiscaBT.Api.Servicios;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AlertasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public AlertasController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult> Listar()
    {
        var (alertas, topDeudores, topGastos) = await AlertasService.GenerarAsync(_db, DateTime.Today);
        return Ok(new { total = alertas.Count, alertas, topDeudores, topGastos });
    }

    [HttpGet("pdf")]
    public async Task<IActionResult> ExportarPdf()
    {
        var (alertas, topDeudores, topGastos) = await AlertasService.GenerarAsync(_db, DateTime.Today);
        var lineas = new List<string> { $"Alertas FiscaBT {DateTime.Today:yyyy-MM-dd} ({alertas.Count})" };
        lineas.AddRange(alertas.Select(a => $"[{a.Tipo}] {a.Mensaje}"));
        lineas.Add("--- Top 5 clientes que mas deben ---");
        lineas.AddRange(topDeudores.Select(d => $"{d.Nombre}: ${d.Total:F2}"));
        lineas.Add("--- Top 5 gastos del mes ---");
        lineas.AddRange(topGastos.Select(g => $"{g.Nombre}: ${g.Total:F2}"));
        return File(ExportacionesController.GenerarPdfSimple(lineas.ToArray()), "application/pdf", $"alertas-{DateTime.Today:yyyy-MM-dd}.pdf");
    }
}
