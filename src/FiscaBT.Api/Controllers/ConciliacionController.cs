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
public class ConciliacionController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ConciliacionController(FiscaDbContext db) => _db = db;

    [HttpPost("subir-archivo")]
    public async Task<ActionResult> SubirArchivo(IFormFile archivo)
    {
        if (archivo == null || archivo.Length == 0) return BadRequest("Sube un archivo CSV");

        string contenido;
        using (var reader = new StreamReader(archivo.OpenReadStream()))
            contenido = await reader.ReadToEndAsync();

        var lineas = ConciliacionService.ParsearCsv(contenido);
        if (lineas.Count == 0) return BadRequest("El CSV no tiene líneas válidas (folio,total,fecha,referencia)");

        var facturas = await _db.Facturas
            .Select(f => new FacturaResumen(f.Id, f.Folio, f.Total))
            .ToListAsync();
        var resultados = ConciliacionService.Conciliar(lineas, facturas);
        var ahora = DateTime.UtcNow;

        var anteriores = await _db.Conciliacion.ToListAsync();
        _db.Conciliacion.RemoveRange(anteriores);
        var entidades = resultados.Select(r => new Conciliacion
        {
            Folio = r.Folio,
            FacturaId = r.FacturaId,
            TotalSistema = r.TotalSistema,
            TotalArchivo = r.TotalArchivo,
            Diferencia = r.Diferencia,
            Estado = r.Estado,
            Referencia = r.Referencia,
            Fecha = ahora
        }).ToList();
        _db.Conciliacion.AddRange(entidades);
        _db.Auditoria.Add(new Auditoria
        {
            Quien = User?.FindFirst(ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "CONCILIACION_SUBIR",
            Detalle = $"Archivo {archivo.FileName}: {resultados.Count} resultados, {resultados.Count(r => r.Estado == ConciliacionService.Conciliada)} conciliadas",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = ahora
        });
        await _db.SaveChangesAsync();
        return Ok(entidades);
    }

    [HttpGet("reporte")]
    public async Task<ActionResult> Reporte()
        => Ok(await _db.Conciliacion.OrderBy(c => c.Id).ToListAsync());
}
