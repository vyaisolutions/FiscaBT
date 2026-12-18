using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CobroController : ControllerBase
{
    private readonly FiscaDbContext _db;
    private readonly IConfiguration _config;
    public CobroController(FiscaDbContext db, IConfiguration config) { _db = db; _config = config; }

    [HttpPost("/api/Facturas/{id}/link-cobro")]
    [Authorize]
    public async Task<ActionResult> CrearLink(int id)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        var ahora = DateTime.UtcNow;
        var vigente = await _db.LinksCobro
            .FirstOrDefaultAsync(l => l.FacturaId == id && l.Expira > ahora);
        if (vigente == null)
        {
            vigente = new LinkCobro { FacturaId = id, Token = PortalController.GenerarToken(), Expira = ahora.AddDays(7) };
            _db.LinksCobro.Add(vigente);
            await _db.SaveChangesAsync();
        }
        _db.Auditoria.Add(new Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "LINK_COBRO",
            Detalle = $"Factura {f.Folio}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { token = vigente.Token, url = $"/pagar/{vigente.Token}", expira = vigente.Expira });
    }

    [HttpGet("/api/Pagar/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult> Ver(string token)
    {
        var datos = await DatosLinkAsync(token);
        if (datos == null) return NotFound();
        var (f, cliente, abonado) = datos.Value;
        return Ok(new
        {
            folio = f.Folio,
            cliente = cliente.Nombre,
            total = f.Total,
            abonado,
            saldo = Math.Max(0m, f.Total - abonado),
            estadoCobro = f.EstadoCobro,
            expira = (await _db.LinksCobro.FirstAsync(l => l.Token == token)).Expira,
            banco = _config["BANCO_NOMBRE"] ?? "",
            clabe = _config["CUENTA_CLABE"] ?? "",
            cuenta = _config["CUENTA_NUMERO"] ?? "",
            tarjetaDisponible = TarjetaDisponible()
        });
    }

    [HttpPost("/api/Pagar/{token}/marcar-pagado")]
    [AllowAnonymous]
    public async Task<ActionResult> MarcarPagado(string token, [FromBody] PagoLinkDto dto)
    {
        var datos = await DatosLinkAsync(token);
        if (datos == null) return NotFound();
        var (f, cliente, abonado) = datos.Value;
        var saldo = Math.Max(0m, f.Total - abonado);
        if (saldo <= 0) return BadRequest("La factura ya esta pagada");
        var monto = dto.Monto is > 0 ? dto.Monto.Value : saldo;
        var pagos = new PagosNotasController(_db);
        var resultado = await pagos.RegistrarAbono(f.Id,
            new AbonoDto(monto, DateTime.UtcNow, string.IsNullOrWhiteSpace(dto.Metodo) ? "Transferencia" : dto.Metodo));
        if (resultado is BadRequestObjectResult mal) return mal;
        _db.Auditoria.Add(new Auditoria
        {
            Quien = $"link:{token.Substring(0, Math.Min(8, token.Length))}",
            Accion = "PAGO_LINK",
            Detalle = $"Factura {f.Folio} monto {monto}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        _db.Notificaciones.Add(new Notificacion
        {
            Tipo = "PAGO_LINK",
            Mensaje = $"Pago marcado desde link: factura {f.Folio} por ${monto}",
            Fecha = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { pagado = true, monto, saldoRestante = Math.Max(0m, saldo - monto) });
    }

    [HttpPost("/api/Pagar/{token}/pagar-tarjeta")]
    [AllowAnonymous]
    public async Task<ActionResult> PagarTarjeta(string token, [FromBody] PagoLinkDto dto)
    {
        var datos = await DatosLinkAsync(token);
        if (datos == null) return NotFound();
        var (f, cliente, abonado) = datos.Value;
        var saldo = Math.Max(0m, f.Total - abonado);
        if (saldo <= 0) return BadRequest("La factura ya esta pagada");
        var modo = await ModoPagoAsync();
        if (modo == "live") return BadRequest("Modo live deshabilitado en este servidor");
        if (modo != "prueba") return BadRequest("Activa MODO_PAGO=prueba para simular pagos con tarjeta");
        var proveedor = !string.IsNullOrWhiteSpace(_config["STRIPE_SECRET_KEY"]) ? "stripe"
            : !string.IsNullOrWhiteSpace(_config["MERCADO_PAGO_TOKEN"]) ? "mercadopago" : null;
        if (proveedor == null) return BadRequest("Pagos con tarjeta no configurados; usa transferencia");
        var monto = dto.Monto is > 0 ? dto.Monto.Value : saldo;
        var pagos = new PagosNotasController(_db);
        var resultado = await pagos.RegistrarAbono(f.Id,
            new AbonoDto(monto, DateTime.UtcNow, "Tarjeta (prueba)"));
        if (resultado is BadRequestObjectResult mal) return mal;
        _db.Auditoria.Add(new Auditoria
        {
            Quien = $"link:{token.Substring(0, Math.Min(8, token.Length))}",
            Accion = "PAGO_TARJETA_SIMULADO",
            Detalle = $"Factura {f.Folio} monto {monto} proveedor {proveedor} (PRUEBA, no se cobro real)",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        _db.Notificaciones.Add(new Notificacion
        {
            Tipo = "PAGO_TARJETA",
            Mensaje = $"Pago con tarjeta simulado: factura {f.Folio} por ${monto}",
            Fecha = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { pagado = true, simulado = true, monto, proveedor, saldoRestante = Math.Max(0m, saldo - monto) });
    }

    private async Task<string> ModoPagoAsync()
    {
        var deDb = await _db.ConfigValores.Where(c => c.Clave == "ModoPago").Select(c => c.Valor).FirstOrDefaultAsync();
        return ((string.IsNullOrWhiteSpace(deDb) ? null : deDb) ?? _config["MODO_PAGO"] ?? "manual").Trim().ToLowerInvariant();
    }

    private bool TarjetaDisponible()
    {
        var modoEnv = (_config["MODO_PAGO"] ?? "").Trim().ToLowerInvariant();
        if (modoEnv == "live") return false;
        if (!string.IsNullOrWhiteSpace(_config["STRIPE_SECRET_KEY"])) return true;
        if (!string.IsNullOrWhiteSpace(_config["MERCADO_PAGO_TOKEN"])) return true;
        return false;
    }

    private async Task<(Factura f, Cliente cliente, decimal abonado)?> DatosLinkAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var link = await _db.LinksCobro.FirstOrDefaultAsync(l => l.Token == token);
        if (link == null || link.Expira <= DateTime.UtcNow) return null;
        var f = await _db.Facturas.FindAsync(link.FacturaId);
        if (f == null) return null;
        var cliente = await _db.Clientes.FindAsync(f.ClienteId);
        if (cliente == null) return null;
        var montos = await _db.Abonos.Where(a => a.FacturaId == f.Id).Select(a => a.Monto).ToListAsync();
        return (f, cliente, montos.Sum());
    }

    public record PagoLinkDto(decimal? Monto, string? Metodo);
}
