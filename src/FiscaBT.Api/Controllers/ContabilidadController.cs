using FiscaBT.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Text;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class ContabilidadController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ContabilidadController(FiscaDbContext db) => _db = db;

    public static readonly string[] CategoriasGasto =
        new[] { "Renta", "Luz", "Internet", "Gasolina", "Material", "Otros" };

    public static string NormalizarCategoria(string? categoria)
    {
        var c = (categoria ?? "").Trim();
        return CategoriasGasto.FirstOrDefault(x => x.Equals(c, StringComparison.OrdinalIgnoreCase)) ?? "";
    }

    private string Quien => User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido";
    private string Ip => HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida";

    private void Auditar(string accion, string detalle)
    {
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = Quien, Accion = accion, Detalle = detalle, Ip = Ip, Cuando = DateTime.UtcNow
        });
    }

    [HttpGet("resumen")]
    public async Task<ActionResult> Resumen(int? anio, int? mes, int? empresaId)
    {
        var hoy = DateTime.Today;
        int a = anio ?? hoy.Year, m = mes ?? hoy.Month;
        if (m < 1 || m > 12) return BadRequest("Mes invalido");
        var facturas = await _db.Facturas
            .Where(f => f.Fecha.Year == a && f.Fecha.Month == m && (!empresaId.HasValue || f.EmpresaId == empresaId.Value))
            .ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId)).ToListAsync();
        var gastos = await _db.Gastos
            .Where(g => g.Fecha.Year == a && g.Fecha.Month == m && (!empresaId.HasValue || g.EmpresaId == empresaId.Value))
            .ToListAsync();
        var facturado = facturas.Sum(f => f.Total);
        var ivaCobrado = facturas.Where(f => f.EstadoCobro == "Pagada").Sum(f => f.Iva);
        var ivaPorCobrar = facturas.Where(f => f.EstadoCobro != "Pagada").Sum(f => f.Iva);
        var totalComisiones = comisiones.Sum(c => c.MontoComision);
        var neto = facturado - totalComisiones;
        var totalGastos = gastos.Sum(g => g.Monto);
        var cerrado = await _db.MesesCerrados.AnyAsync(x => x.Anio == a && x.Mes == m);
        return Ok(new
        {
            anio = a, mes = m, facturado, ivaCobrado, ivaPorCobrar,
            comisiones = totalComisiones, neto, gastos = totalGastos,
            utilidad = facturado - totalGastos, cerrado
        });
    }

    [HttpGet("exportar-excel")]
    public async Task<IActionResult> ExportarExcel(int? anio, int? mes, int? empresaId)
    {
        var hoy = DateTime.Today;
        int a = anio ?? hoy.Year, m = mes ?? hoy.Month;
        var facturas = await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.Fecha.Year == a && f.Fecha.Month == m && (!empresaId.HasValue || f.EmpresaId == empresaId.Value))
            .OrderBy(f => f.Fecha).ToListAsync();
        var gastos = await _db.Gastos.Include(g => g.Proveedor)
            .Where(g => g.Fecha.Year == a && g.Fecha.Month == m && (!empresaId.HasValue || g.EmpresaId == empresaId.Value))
            .OrderBy(g => g.Fecha).ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId))
            .ToDictionaryAsync(c => c.FacturaId);
        var facturado = facturas.Sum(f => f.Total);
        var totalCom = comisiones.Values.Sum(c => c.MontoComision);
        var totalGastos = gastos.Sum(g => g.Monto);
        var resumen = new List<string[]>
        {
            new[] { "Periodo", $"{a}-{m:D2}" },
            new[] { "Facturado", facturado.ToString("F2") },
            new[] { "IVA cobrado", facturas.Where(f => f.EstadoCobro == "Pagada").Sum(f => f.Iva).ToString("F2") },
            new[] { "IVA por cobrar", facturas.Where(f => f.EstadoCobro != "Pagada").Sum(f => f.Iva).ToString("F2") },
            new[] { "Comisiones", totalCom.ToString("F2") },
            new[] { "Neto", (facturado - totalCom).ToString("F2") },
            new[] { "Gastos", totalGastos.ToString("F2") },
            new[] { "Utilidad", (facturado - totalGastos).ToString("F2") }
        };
        var filasFac = facturas.Select(f => new[]
        {
            f.Folio, f.Fecha.ToString("yyyy-MM-dd"), f.Cliente?.Nombre ?? "",
            f.Subtotal.ToString("F2"), f.Iva.ToString("F2"), f.Total.ToString("F2"), f.EstadoCobro ?? ""
        }).ToList();
        var filasGas = gastos.Select(g => new[]
        {
            g.Fecha.ToString("yyyy-MM-dd"), g.Proveedor?.Nombre ?? "", g.Concepto,
            g.Monto.ToString("F2"), g.Categoria ?? "", g.Estado ?? ""
        }).ToList();
        Auditar("EXPORTAR_CONTABILIDAD", $"Excel contador {a}-{m:D2}");
        await _db.SaveChangesAsync();
        return File(GenerarXlsx(resumen, filasFac, filasGas),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"contabilidad-{a}-{m:D2}.xlsx");
    }

    [HttpPost("cerrar-mes")]
    public async Task<IActionResult> CerrarMes([FromBody] MesDto datos)
    {
        if (datos.Mes < 1 || datos.Mes > 12) return BadRequest("Mes invalido");
        if (!await _db.MesesCerrados.AnyAsync(x => x.Anio == datos.Anio && x.Mes == datos.Mes))
            _db.MesesCerrados.Add(new FiscaBT.Api.Models.MesCerrado
            {
                Anio = datos.Anio, Mes = datos.Mes, CerradoPor = Quien
            });
        Auditar("CIERRE_MES", $"{datos.Anio}-{datos.Mes:D2}");
        await _db.SaveChangesAsync();
        return Ok(new { cerrado = true, datos.Anio, datos.Mes });
    }

    [HttpPost("reabrir-mes")]
    public async Task<IActionResult> ReabrirMes([FromBody] ReabrirDto datos)
    {
        if (datos.Confirmacion != "REABRIR") return BadRequest("Escribe REABRIR para confirmar");
        var fila = await _db.MesesCerrados.FirstOrDefaultAsync(x => x.Anio == datos.Anio && x.Mes == datos.Mes);
        if (fila == null) return NotFound();
        _db.MesesCerrados.Remove(fila);
        Auditar("REAPERTURA_MES", $"{datos.Anio}-{datos.Mes:D2}");
        await _db.SaveChangesAsync();
        return Ok(new { reabierto = true });
    }

    public record MesDto(int Anio, int Mes);
    public record ReabrirDto(int Anio, int Mes, string? Confirmacion);

    private static void Escribir(ZipArchive zip, string nombre, string contenido)
    {
        var entry = zip.CreateEntry(nombre);
        using var w = new StreamWriter(entry.Open(), Encoding.UTF8);
        w.Write(contenido);
    }

    private static string Celda(string valor) =>
        $"<c t=\"inlineStr\"><is><t>{System.Security.SecurityElement.Escape(valor) ?? ""}</t></is></c>";

    private static string Hoja(string[] head, List<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/main\"><sheetData><row r=\"1\">");
        foreach (var h in head) sb.Append(Celda(h));
        sb.Append("</row>");
        for (int i = 0; i < rows.Count; i++)
        {
            sb.Append($"<row r=\"{i + 2}\">");
            foreach (var v in rows[i]) sb.Append(Celda(v));
            sb.Append("</row>");
        }
        return sb.Append("</sheetData></worksheet>").ToString();
    }

    public static byte[] GenerarXlsx(List<string[]> resumen, List<string[]> facturas, List<string[]> gastos)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet3.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Resumen\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Facturas\" sheetId=\"2\" r:id=\"rId2\"/><sheet name=\"Gastos\" sheetId=\"3\" r:id=\"rId3\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet3.xml\"/></Relationships>");
            Escribir(zip, "xl/worksheets/sheet1.xml", Hoja(new[] { "Concepto", "Valor" }, resumen));
            Escribir(zip, "xl/worksheets/sheet2.xml", Hoja(new[] { "Folio", "Fecha", "Cliente", "Subtotal", "IVA", "Total", "Estado" }, facturas));
            Escribir(zip, "xl/worksheets/sheet3.xml", Hoja(new[] { "Fecha", "Proveedor", "Concepto", "Monto", "Categoria", "Estado" }, gastos));
        }
        return ms.ToArray();
    }
}
