using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Authorization;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClientesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ClientesController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<FiscaBT.Api.Models.Pagina<Cliente>>> Get(string? buscar, int? empresaId = null, int page = 1, int pageSize = 20)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = _db.Clientes.AsQueryable();
        if (empresaId.HasValue)
            q = q.Where(c => c.EmpresaId == empresaId.Value);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            q = q.Where(c => c.Nombre.Contains(term) || c.Rfc.Contains(term) || c.Email.Contains(term));
        }
        var total = await q.CountAsync();
        var items = await q.OrderBy(c => c.Nombre).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new FiscaBT.Api.Models.Pagina<Cliente>(total, page, pageSize, items));
    }

    [HttpGet("{id}/historial")]
    public async Task<ActionResult> Historial(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        var facturas = await _db.Facturas
            .Where(f => f.ClienteId == id)
            .OrderByDescending(f => f.Fecha)
            .ToListAsync();
        var facturaIds = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones
            .Where(c => facturaIds.Contains(c.FacturaId))
            .ToDictionaryAsync(c => c.FacturaId);
        var items = facturas.Select(f => new
        {
            f.Id,
            f.Folio,
            f.Fecha,
            f.Subtotal,
            f.Iva,
            f.Total,
            Neto = comisiones.TryGetValue(f.Id, out var com) ? com.NetoComercio : 0m
        }).ToList();
        return Ok(new
        {
            Cliente = new { cliente.Id, cliente.Nombre, cliente.Rfc, cliente.Email, cliente.Telefono, cliente.Notas },
            Facturas = items,
            TotalFacturado = facturas.Sum(f => f.Total),
            TotalPagado = facturas.Where(f => f.EstadoCobro == "Pagada").Sum(f => f.Total),
            TotalPendiente = facturas.Where(f => f.EstadoCobro != "Pagada").Sum(f => f.Total),
            TotalNetoRecibido = comisiones.Values.Sum(c => c.NetoComercio),
            CantidadFacturas = facturas.Count,
            UltimaFactura = items.FirstOrDefault()
        });
    }

    [HttpPost("importar-excel")]
    public async Task<ActionResult> ImportarExcel(IFormFile archivo)
    {
        if (archivo == null || archivo.Length == 0) return BadRequest("Sube un archivo Excel");
        using var ms = new MemoryStream();
        await archivo.CopyToAsync(ms);
        ms.Position = 0;
        var filas = LeerClientesXlsx(ms);
        var existentes = await _db.Clientes.Select(c => c.Rfc).ToListAsync();
        var set = existentes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var importados = 0;
        var ya = 0;
        foreach (var f in filas)
        {
            if (string.IsNullOrWhiteSpace(f.Rfc) || set.Contains(f.Rfc)) { ya++; continue; }
            _db.Clientes.Add(new Cliente { Nombre = f.Nombre, Rfc = f.Rfc, Email = f.Email, Telefono = f.Telefono });
            set.Add(f.Rfc);
            importados++;
        }
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "IMPORTAR_CLIENTES",
            Detalle = $"Importados {importados}, ya existían {ya}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { importados, yaExistian = ya, mensaje = $"Se importaron {importados} clientes, {ya} ya existían" });
    }

    private record ClienteImport(string Nombre, string Rfc, string Email, string Telefono);

    private static List<ClienteImport> LeerClientesXlsx(Stream stream)
    {
        var result = new List<ClienteImport>();
        try
        {
            using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, true);
            var entry = zip.GetEntry("xl/worksheets/sheet1.xml");
            if (entry == null) return result;
            using var reader = new StreamReader(entry.Open());
            var xml = reader.ReadToEnd();
            foreach (System.Text.RegularExpressions.Match row in System.Text.RegularExpressions.Regex.Matches(xml, "<row[^>]*>(.*?)</row>", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                var cells = new List<string>();
                foreach (System.Text.RegularExpressions.Match cell in System.Text.RegularExpressions.Regex.Matches(row.Groups[1].Value, "<t>(.*?)</t>", System.Text.RegularExpressions.RegexOptions.Singleline))
                    cells.Add(System.Net.WebUtility.HtmlDecode(cell.Groups[1].Value));
                if (cells.Count >= 4 && !cells[1].Equals("RFC", StringComparison.OrdinalIgnoreCase))
                    result.Add(new ClienteImport(cells[0], cells[1], cells[2], cells[3]));
            }
        }
        catch { }
        return result;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Cliente>> Get(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        return cliente;
    }

    private string? ValidarCliente(Cliente c)
    {
        if (string.IsNullOrWhiteSpace(c.Nombre)) return "El cliente debe tener nombre";
        if (FiscaBT.Api.Servicios.Higiene.TieneHtml(c.Nombre) || FiscaBT.Api.Servicios.Higiene.TieneHtml(c.Notas)) return "No se permite HTML en nombre ni notas";
        var rfc = (c.Rfc ?? "").Trim();
        if (rfc.Length != 12 && rfc.Length != 13) return "El RFC debe tener 12 o 13 caracteres";
        var regimen = (c.RegimenFiscal ?? "").Trim();
        if (regimen != "" && (regimen.Length != 3 || !regimen.All(char.IsDigit))) return "Regimen fiscal invalido (3 digitos SAT)";
        var uso = (c.UsoCFDI ?? "").Trim().ToUpperInvariant();
        if (uso != "" && !FiscaBT.Api.Servicios.FiscalesCatalogos.UsosCFDI.Contains(uso)) return "Uso CFDI invalido";
        var cp = (c.CodigoPostal ?? "").Trim();
        if (cp != "" && (cp.Length != 5 || !cp.All(char.IsDigit))) return "Codigo postal invalido (5 digitos)";
        try { _ = new System.Net.Mail.MailAddress(c.Email ?? ""); }
        catch { return "El email no tiene formato válido"; }
        if (string.IsNullOrWhiteSpace(c.Email) || !c.Email.Contains("@")) return "El email no tiene formato válido";
        return null;
    }

    [HttpPost]
    public async Task<ActionResult<Cliente>> Post(Cliente cliente)
    {
        if (ValidarCliente(cliente) is string error) return BadRequest(error);
        _db.Clientes.Add(cliente);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "CREAR_CLIENTE",
            Detalle = $"Cliente {cliente.Nombre} {cliente.Rfc}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = cliente.Id }, cliente);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Put(int id, Cliente cliente)
    {
        if (id != cliente.Id) return BadRequest();
        if (ValidarCliente(cliente) is string error) return BadRequest(error);
        var existing = await _db.Clientes.FindAsync(id);
        if (existing == null) return NotFound();
        existing.Nombre = cliente.Nombre;
        existing.Rfc = cliente.Rfc;
        existing.Email = cliente.Email;
        existing.Telefono = cliente.Telefono;
        existing.Notas = cliente.Notas;
        existing.RegimenFiscal = cliente.RegimenFiscal ?? "";
        existing.UsoCFDI = (cliente.UsoCFDI ?? "").Trim().ToUpperInvariant();
        existing.CodigoPostal = cliente.CodigoPostal ?? "";
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var cliente = await _db.Clientes.FindAsync(id);
        if (cliente == null) return NotFound();
        _db.Clientes.Remove(cliente);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
