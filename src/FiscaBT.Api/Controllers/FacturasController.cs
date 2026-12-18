using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Authorization;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FacturasController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public FacturasController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<FiscaBT.Api.Models.Pagina<Factura>>> Get(string? buscar, DateTime? desde, DateTime? hasta, string? decision, string? vencimiento, int? clienteId, decimal? montoMin, string? estadoCobro, string? mes, int? empresaId = null, int page = 1, int pageSize = 20)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = _db.Facturas.Include(f => f.Cliente).AsQueryable();
        if (empresaId.HasValue)
            q = q.Where(f => f.EmpresaId == empresaId.Value);
        if (clienteId.HasValue)
            q = q.Where(f => f.ClienteId == clienteId.Value);
        if (montoMin.HasValue)
            q = q.Where(f => f.Total >= montoMin.Value);
        if (!string.IsNullOrWhiteSpace(mes) && mes.Trim().Length >= 7
            && int.TryParse(mes.Trim().Substring(0, 4), out var mesAnio)
            && int.TryParse(mes.Trim().Substring(5, 2), out var mesNum)
            && mesNum >= 1 && mesNum <= 12)
            q = q.Where(f => f.Fecha.Year == mesAnio && f.Fecha.Month == mesNum);
        if (!string.IsNullOrWhiteSpace(estadoCobro))
        {
            var clave = estadoCobro.Trim().ToUpperInvariant();
            if (clave == "VENCIDA")
            {
                var hoy = DateTime.UtcNow.Date;
                q = q.Where(f => f.EstadoCobro == "Pendiente" && f.FechaVencimiento != null && f.FechaVencimiento < hoy);
            }
            else
            {
                var estado = clave switch
                {
                    "PAGADA" or "COBRADA" => "Pagada",
                    "PENDIENTE" => "Pendiente",
                    "PARCIAL" => "Parcial",
                    _ => estadoCobro.Trim()
                };
                q = q.Where(f => f.EstadoCobro == estado);
            }
        }
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            var esMonto = decimal.TryParse(term, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var monto);
            q = q.Where(f => f.Folio.Contains(term) || f.FolioFiscal.Contains(term) || f.Descripcion.Contains(term) || f.Notas.Contains(term) || (f.Cliente != null && f.Cliente.Nombre.Contains(term)) || (esMonto && (f.Total == monto || f.Subtotal == monto)));
        }
        if (desde.HasValue)
            q = q.Where(f => f.Fecha >= desde.Value);
        if (hasta.HasValue)
            q = q.Where(f => f.Fecha < hasta.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(decision))
        {
            var d = decision.Trim().ToUpperInvariant();
            q = q.Where(f => _db.Antifraude.Any(a => a.FacturaId == f.Id && a.Decision == d));
        }
        if (!string.IsNullOrWhiteSpace(vencimiento))
        {
            var hoy = DateTime.UtcNow.Date;
            var en7 = hoy.AddDays(7);
            q = vencimiento.Trim().ToUpperInvariant() switch
            {
                "VENCIDAS" => q.Where(f => f.FechaVencimiento != null && f.FechaVencimiento < hoy && f.EstadoCobro != "Pagada"),
                "POR_VENCER" => q.Where(f => f.FechaVencimiento != null && f.FechaVencimiento >= hoy && f.FechaVencimiento <= en7 && f.EstadoCobro != "Pagada"),
                "VIGENTES" => q.Where(f => f.FechaVencimiento == null || f.FechaVencimiento > en7 || f.EstadoCobro == "Pagada"),
                _ => q
            };
        }
        var totalFacturas = await q.CountAsync();
        var totalMonto = (await q.Select(f => f.Total).ToListAsync()).Sum();
        var itemsFac = await q.OrderByDescending(f => f.Fecha).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new FiscaBT.Api.Models.Pagina<Factura>(totalFacturas, page, pageSize, itemsFac, totalMonto));
    }

    [HttpGet("por-cliente/{clienteId}")]
    public async Task<ActionResult<List<Factura>>> GetByCliente(int clienteId)
        => await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.ClienteId == clienteId).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<Factura>> Post(Factura factura)
    {
        if (factura.Subtotal <= 0)
            return BadRequest("El Subtotal debe ser mayor a 0");
        if (!await _db.Clientes.AnyAsync(c => c.Id == factura.ClienteId))
            return BadRequest("El ClienteId no existe");
        if (await _db.Facturas.AnyAsync(f => f.ClienteId == factura.ClienteId && f.Folio == factura.Folio))
            return BadRequest("Ese folio ya existe para este cliente");
        if (FiscaBT.Api.Servicios.Higiene.TieneHtml(factura.Notas) || FiscaBT.Api.Servicios.Higiene.TieneHtml(factura.Descripcion))
            return BadRequest("No se permite HTML en notas ni descripcion");
        if (ValidarFiscales(factura) is string errorFiscal) return BadRequest(errorFiscal);
        if (string.IsNullOrWhiteSpace(factura.UsoCFDI))
        {
            var cliUso = await _db.Clientes.Where(c => c.Id == factura.ClienteId).Select(c => c.UsoCFDI).FirstOrDefaultAsync();
            factura.UsoCFDI = string.IsNullOrWhiteSpace(cliUso) ? "G03" : cliUso.Trim().ToUpperInvariant();
        }
        if (string.IsNullOrWhiteSpace(factura.EstadoCobro)) factura.EstadoCobro = "Pendiente";
        var desc = Math.Clamp(factura.DescuentoPorcentaje, 0m, 100m);
        var baseDesc = Math.Round(factura.Subtotal * (1m - desc / 100m), 2, MidpointRounding.AwayFromZero);
        (factura.Iva, factura.Total) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularFactura(baseDesc);
        if (string.IsNullOrWhiteSpace(factura.FolioFiscal)) factura.FolioFiscal = Guid.NewGuid().ToString();
        _db.Facturas.Add(factura);
        if (factura.ConceptoId.HasValue)
        {
            var concepto = await _db.Conceptos.FindAsync(factura.ConceptoId.Value);
            if (concepto?.ProductoId != null)
            {
                var producto = await _db.Productos.FindAsync(concepto.ProductoId.Value);
                if (producto != null) producto.Stock = Math.Max(0, producto.Stock - 1);
            }
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "CREAR_FACTURA",
            Detalle = $"Factura {factura.Folio} Cliente {factura.ClienteId}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = factura.Id }, factura);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Factura>> Get(int id)
    {
        var factura = await _db.Facturas.Include(f => f.Cliente)
            .FirstOrDefaultAsync(f => f.Id == id);
        if (factura == null) return NotFound();
        return factura;
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Put(int id, Factura factura)
    {
        if (id != factura.Id) return BadRequest();
        if (factura.Subtotal <= 0)
            return BadRequest("El Subtotal debe ser mayor a 0");
        if (!await _db.Clientes.AnyAsync(c => c.Id == factura.ClienteId))
            return BadRequest("El ClienteId no existe");
        var existing = await _db.Facturas.FindAsync(id);
        if (existing == null) return NotFound();
        if (await _db.MesesCerrados.AnyAsync(m => m.Anio == existing.Fecha.Year && m.Mes == existing.Fecha.Month)
            || await _db.MesesCerrados.AnyAsync(m => m.Anio == factura.Fecha.Year && m.Mes == factura.Fecha.Month))
            return BadRequest("Mes cerrado, no se puede editar");
        if (await _db.Facturas.AnyAsync(f => f.Id != id && f.ClienteId == factura.ClienteId && f.Folio == factura.Folio))
            return BadRequest("Ese folio ya existe para este cliente");
        if (FiscaBT.Api.Servicios.Higiene.TieneHtml(factura.Notas) || FiscaBT.Api.Servicios.Higiene.TieneHtml(factura.Descripcion))
            return BadRequest("No se permite HTML en notas ni descripcion");
        if (ValidarFiscales(factura) is string errorFiscalPut) return BadRequest(errorFiscalPut);
        existing.ClienteId = factura.ClienteId;
        existing.MetodoPago = factura.MetodoPago;
        existing.FormaPago = factura.FormaPago;
        existing.UsoCFDI = string.IsNullOrWhiteSpace(factura.UsoCFDI) ? existing.UsoCFDI : factura.UsoCFDI.Trim().ToUpperInvariant();
        existing.FechaVencimiento = factura.FechaVencimiento;
        existing.EstadoCobro = string.IsNullOrWhiteSpace(factura.EstadoCobro) ? existing.EstadoCobro : factura.EstadoCobro;
        existing.FechaPago = factura.FechaPago;
        existing.Folio = factura.Folio;
        existing.Subtotal = factura.Subtotal;
        existing.Fecha = factura.Fecha;
        existing.Status = factura.Status;
        (existing.Iva, existing.Total) = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularFactura(existing.Subtotal);
        var calc = FiscaBT.Api.Servicios.CalculosFinancieros.CalcularComision(existing.Total);
        foreach (var c in await _db.Comisiones.Where(c => c.FacturaId == id).ToListAsync())
        {
            c.TotalFactura = existing.Total;
            c.MontoComision = calc.MontoComision;
            c.IvaComision = calc.IvaComision;
            c.NetoComercio = calc.NetoComercio;
            c.FechaCalculo = DateTime.UtcNow;
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EDITAR_FACTURA",
            Detalle = $"Factura {existing.Folio} editada",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static string? ValidarFiscales(FiscaBT.Api.Models.Factura factura)
    {
        factura.MetodoPago = (factura.MetodoPago ?? "").Trim().ToUpperInvariant();
        if (factura.MetodoPago == "") factura.MetodoPago = "PUE";
        if (!FiscaBT.Api.Servicios.FiscalesCatalogos.MetodosPago.Contains(factura.MetodoPago))
            return "Metodo de pago invalido: usa PUE o PPD";
        factura.FormaPago = (factura.FormaPago ?? "").Trim();
        if (factura.FormaPago == "") factura.FormaPago = "03";
        if (!FiscaBT.Api.Servicios.FiscalesCatalogos.FormasPago.Contains(factura.FormaPago))
            return "Forma de pago invalida: usa 01, 03 o 04";
        factura.UsoCFDI = (factura.UsoCFDI ?? "").Trim().ToUpperInvariant();
        if (factura.UsoCFDI != "" && !FiscaBT.Api.Servicios.FiscalesCatalogos.UsosCFDI.Contains(factura.UsoCFDI))
            return "Uso CFDI invalido";
        return null;
    }

    [HttpGet("siguiente-folio")]
    public async Task<ActionResult> SiguienteFolio(int clienteId)
    {
        if (!await _db.Clientes.AnyAsync(c => c.Id == clienteId)) return BadRequest("El ClienteId no existe");
        var usados = (await _db.Facturas.Where(f => f.ClienteId == clienteId).Select(f => f.Folio).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var n = 1;
        while (usados.Contains($"F-{n:000}")) n++;
        return Ok(new { folio = $"F-{n:000}" });
    }

    [HttpPost("{id}/clonar")]
    public async Task<ActionResult<Factura>> Clonar(int id)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        var baseFolio = f.Folio + "-C";
        var folio = baseFolio;
        var n = 1;
        while (await _db.Facturas.AnyAsync(x => x.ClienteId == f.ClienteId && x.Folio == folio))
            folio = $"{baseFolio}{++n}";
        var copia = new Factura
        {
            ClienteId = f.ClienteId,
            Folio = folio,
            Subtotal = f.Subtotal,
            Iva = f.Iva,
            Total = f.Total,
            Fecha = DateTime.UtcNow,
            Status = "Pendiente",
            FechaVencimiento = f.FechaVencimiento,
            EstadoCobro = "Pendiente",
            Notas = f.Notas
        };
        _db.Facturas.Add(copia);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = copia.Id }, copia);
    }

    [HttpPost("{id}/generar-siguiente-mes")]
    public async Task<ActionResult<Factura>> GenerarSiguienteMes(int id)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        var baseFolio = f.Folio + "-M";
        var folio = baseFolio;
        var n = 1;
        while (await _db.Facturas.AnyAsync(x => x.ClienteId == f.ClienteId && x.Folio == folio))
            folio = $"{baseFolio}{++n}";
        var copia = new Factura
        {
            ClienteId = f.ClienteId, Folio = folio, Descripcion = f.Descripcion, ConceptoId = f.ConceptoId,
            Subtotal = f.Subtotal, Iva = f.Iva, Total = f.Total,
            Fecha = f.Fecha.AddMonths(1), FechaVencimiento = f.FechaVencimiento?.AddMonths(1),
            EsRecurrente = true, Frecuencia = "Mensual", Notas = f.Notas, DescuentoPorcentaje = f.DescuentoPorcentaje
        };
        _db.Facturas.Add(copia);
        await _db.SaveChangesAsync();
        return Ok(copia);
    }

    [HttpPost("{id}/marcar-pagada")]
    public async Task<IActionResult> MarcarPagada(int id)
    {
        var f = await _db.Facturas.FindAsync(id);
        if (f == null) return NotFound();
        f.EstadoCobro = "Pagada";
        f.Status = "Pagada";
        f.FechaPago = DateTime.UtcNow;
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "MARCAR_PAGADA",
            Detalle = $"Factura {f.Folio}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(f);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var factura = await _db.Facturas.FindAsync(id);
        if (factura == null) return NotFound();
        if (await _db.MesesCerrados.AnyAsync(m => m.Anio == factura.Fecha.Year && m.Mes == factura.Fecha.Month))
            return BadRequest("Mes cerrado, no se puede borrar");
        _db.Facturas.Remove(factura);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
