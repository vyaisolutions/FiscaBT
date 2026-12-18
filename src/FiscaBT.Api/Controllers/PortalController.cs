using FiscaBT.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PortalController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public PortalController(FiscaDbContext db) => _db = db;

    public static string GenerarToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    [HttpGet("{token}")]
    [AllowAnonymous]
    public async Task<ActionResult> Ver(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return NotFound();
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.PortalToken == token);
        if (cliente == null) return NotFound();
        var facturas = await _db.Facturas
            .Where(f => f.ClienteId == cliente.Id)
            .OrderByDescending(f => f.Fecha)
            .Select(f => new { f.Id, f.Folio, f.Fecha, f.Total, f.EstadoCobro })
            .ToListAsync();
        var saldo = facturas.Where(f => f.EstadoCobro != "Pagada").Sum(f => f.Total);
        return Ok(new { nombre = cliente.Nombre, saldoPendiente = saldo, facturas });
    }

    [HttpGet("{token}/factura/{id}/pdf")]
    [AllowAnonymous]
    public async Task<IActionResult> FacturaPdf(string token, int id)
    {
        if (string.IsNullOrWhiteSpace(token)) return NotFound();
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.PortalToken == token);
        if (cliente == null) return NotFound();
        var f = await _db.Facturas.FirstOrDefaultAsync(x => x.Id == id && x.ClienteId == cliente.Id);
        if (f == null) return NotFound();
        var emp = await _db.Empresas.FirstOrDefaultAsync();
        var lineas = new[]
        {
            "[ FiscaBT ]",
            emp == null ? "" : emp.Nombre,
            $"Folio: {f.Folio}",
            $"Cliente: {cliente.Nombre} RFC {cliente.Rfc}",
            $"Fecha: {f.Fecha:yyyy-MM-dd}",
            $"Subtotal: {f.Subtotal:F2}  IVA: {f.Iva:F2}",
            $"Total: {f.Total:F2}  Estado: {f.EstadoCobro}"
        };
        return File(ExportacionesController.GenerarPdfSimple(lineas), "application/pdf", $"factura-{f.Folio}.pdf");
    }

    [HttpGet("/api/Verificar/{codigo}")]
    [AllowAnonymous]
    public async Task<ActionResult> Verificar(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length < 38) return NotFound();
        var fiscal = codigo.Substring(codigo.Length - 36);
        var folio = codigo.Substring(0, codigo.Length - 37).TrimEnd('-');
        if (string.IsNullOrWhiteSpace(folio)) return NotFound();
        var f = await _db.Facturas.Include(f => f.Cliente)
            .FirstOrDefaultAsync(x => x.Folio == folio && x.FolioFiscal == fiscal);
        if (f == null || f.Cliente == null) return NotFound();
        var rfc = f.Cliente.Rfc ?? "";
        return Ok(new
        {
            folio = f.Folio,
            cliente = f.Cliente.Nombre,
            rfcCorto = rfc.Length >= 4 ? rfc.Substring(0, 4) + "***" : "***",
            monto = f.Total,
            estado = f.EstadoCobro,
            fecha = f.Fecha.ToString("yyyy-MM-dd")
        });
    }

    [HttpPost("/api/Clientes/{id}/portal-link")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> CrearLink(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        if (string.IsNullOrWhiteSpace(cliente.PortalToken))
        {
            cliente.PortalToken = GenerarToken();
            await _db.SaveChangesAsync();
        }
        return Ok(new { token = cliente.PortalToken, url = $"/c/{cliente.PortalToken}" });
    }

    [HttpPost("/api/Clientes/{id}/portal-regenerar")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> RegenerarLink(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        cliente.PortalToken = GenerarToken();
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "REGENERAR_PORTAL",
            Detalle = $"Cliente {cliente.Nombre}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { token = cliente.PortalToken, url = $"/c/{cliente.PortalToken}" });
    }
}
