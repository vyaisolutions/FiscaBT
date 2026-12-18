using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using FiscaBT.Api.Data;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ExportacionesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ExportacionesController(FiscaDbContext db) => _db = db;

    public record FilaExport(string Folio, DateTime Fecha, string Cliente, string Rfc, decimal Subtotal, decimal Iva, decimal Total, decimal? Mdr, decimal? IvaComision, decimal? Neto, int? Score, string Decision, string Email = "", string Telefono = "", string FolioFiscal = "", string EstadoCobro = "");

    private async Task<List<FilaExport>> ObtenerFilas(string? buscar, DateTime? desde, DateTime? hasta, string? decision, int? soloFacturaId = null)
    {
        var q = _db.Facturas.Include(f => f.Cliente).AsQueryable();
        if (soloFacturaId.HasValue) q = q.Where(f => f.Id == soloFacturaId.Value);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var term = buscar.Trim();
            q = q.Where(f => f.Folio.Contains(term) || (f.Cliente != null && f.Cliente.Nombre.Contains(term)));
        }
        if (desde.HasValue) q = q.Where(f => f.Fecha >= desde.Value);
        if (hasta.HasValue) q = q.Where(f => f.Fecha < hasta.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(decision))
        {
            var d = decision.Trim().ToUpperInvariant();
            q = q.Where(f => _db.Antifraude.Any(a => a.FacturaId == f.Id && a.Decision == d));
        }
        var facturas = await q.OrderByDescending(f => f.Fecha).ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId)).ToDictionaryAsync(c => c.FacturaId);
        var antifraude = await _db.Antifraude.Where(a => ids.Contains(a.FacturaId)).ToDictionaryAsync(a => a.FacturaId);
        return facturas.Select(f =>
        {
            comisiones.TryGetValue(f.Id, out var com);
            antifraude.TryGetValue(f.Id, out var af);
            return new FilaExport(
                f.Folio, f.Fecha, f.Cliente?.Nombre ?? "", f.Cliente?.Rfc ?? "",
                f.Subtotal, f.Iva, f.Total,
                com?.MontoComision, com?.IvaComision, com?.NetoComercio,
                af?.Score, af?.Decision ?? "", f.Cliente?.Email ?? "", f.Cliente?.Telefono ?? "",
                f.FolioFiscal ?? "", f.EstadoCobro ?? "");
        }).ToList();
    }

    [HttpGet("facturas-excel")]
    public async Task<IActionResult> FacturasExcel(string? buscar, DateTime? desde, DateTime? hasta, string? decision)
    {
        var filas = await ObtenerFilas(buscar, desde, hasta, decision);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_EXCEL",
            Detalle = $"Facturas exportadas: {filas.Count}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        var bytes = GenerarXlsx(filas);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"facturas-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
    }

    [HttpGet("clientes-excel")]
    public async Task<IActionResult> ClientesExcel()
    {
        var rows = await _db.Clientes.OrderBy(c => c.Id)
            .Select(c => new[] { c.Id.ToString(), c.Nombre, c.Rfc, c.Email, c.Telefono, c.Notas }).ToListAsync();
        return File(GenerarXlsxRespaldo(rows, new List<string[]>(), new List<string[]>()),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"clientes-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("respaldo-completo-excel")]
    public async Task<IActionResult> RespaldoCompleto()
    {
        var clientes = await _db.Clientes.OrderBy(c => c.Id).Select(c => new[] { c.Id.ToString(), c.Nombre, c.Rfc, c.Email, c.Telefono, c.Notas }).ToListAsync();
        var facturas = await ObtenerFilas(null, null, null, null);
        var facturaRows = facturas.Select(f => new[] { f.Folio, f.Fecha.ToString("yyyy-MM-dd"), f.Cliente, f.Rfc, f.Total.ToString(CultureInfo.InvariantCulture) }).ToList();
        var pagos = await _db.Abonos.OrderBy(a => a.Fecha)
            .Select(a => new[] { a.FacturaId.ToString(), a.Fecha.ToString("yyyy-MM-dd"), a.Monto.ToString(CultureInfo.InvariantCulture), a.Metodo })
            .ToListAsync();
        var gastos = await _db.Gastos.Include(g => g.Proveedor).OrderBy(g => g.Fecha)
            .Select(g => new[] { g.Fecha.ToString("yyyy-MM-dd"), g.Proveedor != null ? g.Proveedor.Nombre : "", g.Concepto, g.Monto.ToString(CultureInfo.InvariantCulture), g.Categoria, g.Estado })
            .ToListAsync();
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_RESPALDO_COMPLETO",
            Detalle = "Excel 4 hojas",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return File(GenerarXlsxRespaldo(clientes, facturaRows, pagos, gastos), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"respaldo-completo-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
    }

    private static byte[] GenerarXlsxRespaldo(List<string[]> clientes, List<string[]> facturas, List<string[]> pagos, List<string[]>? gastos = null)
    {
        gastos ??= new List<string[]>();
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet3.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet4.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Clientes\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Facturas\" sheetId=\"2\" r:id=\"rId2\"/><sheet name=\"Gastos\" sheetId=\"3\" r:id=\"rId3\"/><sheet name=\"Pagos\" sheetId=\"4\" r:id=\"rId4\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet3.xml\"/><Relationship Id=\"rId4\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet4.xml\"/></Relationships>");
            Escribir(zip, "xl/worksheets/sheet1.xml", Hoja(new[] { "Id", "Nombre", "RFC", "Email", "Telefono", "Notas" }, clientes));
            Escribir(zip, "xl/worksheets/sheet2.xml", Hoja(new[] { "Folio", "Fecha", "Cliente", "RFC", "Total" }, facturas));
            Escribir(zip, "xl/worksheets/sheet3.xml", Hoja(new[] { "Fecha", "Proveedor", "Concepto", "Monto", "Categoria", "Estado" }, gastos));
            Escribir(zip, "xl/worksheets/sheet4.xml", Hoja(new[] { "FacturaId", "Fecha", "Monto", "Metodo" }, pagos));
        }
        return ms.ToArray();
    }

    private static string Hoja(string[] head, List<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        sb.Append("<row r=\"1\">");
        for (var c = 0; c < head.Length; c++) sb.Append($"<c r=\"{Columna(c)}1\" t=\"inlineStr\"><is><t>{SecurityElementEscape(head[c])}</t></is></c>");
        sb.Append("</row>");
        for (var i = 0; i < rows.Count; i++)
        {
            sb.Append($"<row r=\"{i + 2}\">");
            for (var c = 0; c < rows[i].Length; c++) sb.Append($"<c r=\"{Columna(c)}{i + 2}\" t=\"inlineStr\"><is><t>{SecurityElementEscape(rows[i][c])}</t></is></c>");
            sb.Append("</row>");
        }
        return sb.Append("</sheetData></worksheet>").ToString();
    }

    [HttpGet("reporte-mensual-excel")]
    public async Task<IActionResult> ReporteMensualExcel(int? anio, int? mes)
    {
        var year = anio ?? DateTime.UtcNow.Year;
        var month = mes ?? DateTime.UtcNow.Month;
        var facturas = await _db.Facturas.Where(f => f.Fecha.Year == year && f.Fecha.Month == month).ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId)).ToListAsync();
        var clientesNuevos = await _db.Clientes.CountAsync(c => c.CreadoEn.Year == year && c.CreadoEn.Month == month);
        var cobrado = (decimal)await _db.Abonos.Where(a => ids.Contains(a.FacturaId) && a.Fecha.Year == year && a.Fecha.Month == month).SumAsync(a => (double)a.Monto);
        var facturado = facturas.Sum(f => f.Total);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_REPORTE_MENSUAL",
            Detalle = $"Reporte {year}-{month:00}",
            Ip = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        var pares = new List<(string, string)>
        {
            ("Periodo", $"{year}-{month:00}"),
            ("Total facturado", facturas.Sum(f => f.Total).ToString(CultureInfo.InvariantCulture)),
            ("Total IVA", facturas.Sum(f => f.Iva).ToString(CultureInfo.InvariantCulture)),
            ("Total comisiones", comisiones.Sum(c => c.MontoComision).ToString(CultureInfo.InvariantCulture)),
            ("Total neto", comisiones.Sum(c => c.NetoComercio).ToString(CultureInfo.InvariantCulture)),
            ("Cantidad de facturas", facturas.Count.ToString(CultureInfo.InvariantCulture)),
            ("Cantidad de clientes nuevos", clientesNuevos.ToString(CultureInfo.InvariantCulture)),
            ("Total cobrado", cobrado.ToString(CultureInfo.InvariantCulture)),
            ("Total pendiente", (facturado - cobrado).ToString(CultureInfo.InvariantCulture))
        };
        return File(GenerarXlsxPares(pares, $"{year}-{month:00}"), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reporte-{year}-{month:00}.xlsx");
    }

    private static byte[] GenerarXlsxPares(List<(string Concepto, string Valor)> pares, string periodo = "")
    {
        string Cell(string col, int r, string valor, int estilo) => $"<c r=\"{col}{r}\" t=\"inlineStr\" s=\"{estilo}\"><is><t>{SecurityElementEscape(valor)}</t></is></c>";
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        sb.Append("<cols><col min=\"1\" max=\"1\" width=\"30\" customWidth=\"1\"/><col min=\"2\" max=\"2\" width=\"24\" customWidth=\"1\"/></cols><sheetData>");
        sb.Append($"<row r=\"1\">{Cell("A", 1, "FiscaBT", 1)}</row>");
        sb.Append($"<row r=\"2\">{Cell("A", 2, "Periodo: " + periodo, 5)}</row>");
        sb.Append($"<row r=\"3\">{Cell("A", 3, "Generado: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC", 5)}</row>");
        sb.Append($"<row r=\"5\">{Cell("A", 5, "Concepto", 2)}{Cell("B", 5, "Valor", 2)}</row>");
        for (var i = 0; i < pares.Count; i++)
        {
            var r = i + 6;
            var esTotal = pares[i].Concepto.StartsWith("Total", StringComparison.OrdinalIgnoreCase);
            var estilo = esTotal ? 4 : 3;
            sb.Append($"<row r=\"{r}\">{Cell("A", r, pares[i].Concepto, estilo)}{Cell("B", r, pares[i].Valor, estilo)}</row>");
        }
        sb.Append("</sheetData></worksheet>");
        const string styles = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"4\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"16\"/><color rgb=\"FF0F2040\"/><name val=\"Calibri\"/></font></fonts><fills count=\"4\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF0F2040\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEAF7F0\"/></patternFill></fill></fills><borders count=\"2\"><border/><border><left style=\"thin\"><color rgb=\"FFDFE6F2\"/></left><right style=\"thin\"><color rgb=\"FFDFE6F2\"/></right><top style=\"thin\"><color rgb=\"FFDFE6F2\"/></top><bottom style=\"thin\"><color rgb=\"FFDFE6F2\"/></bottom></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"6\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/><xf numFmtId=\"0\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/></cellXfs></styleSheet>";
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Reporte\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
            Escribir(zip, "xl/styles.xml", styles);
            Escribir(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return ms.ToArray();
    }

    [HttpGet("reporte-mensual-pdf")]
    public async Task<IActionResult> ReporteMensualPdf(int? anio, int? mes)
    {
        var year = anio ?? DateTime.UtcNow.Year;
        var month = mes ?? DateTime.UtcNow.Month;
        var facturas = await _db.Facturas.Where(f => f.Fecha.Year == year && f.Fecha.Month == month).ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId)).ToListAsync();
        var clientesNuevos = await _db.Clientes.CountAsync(c => c.CreadoEn.Year == year && c.CreadoEn.Month == month);
        var cobrado = (decimal)await _db.Abonos.Where(a => ids.Contains(a.FacturaId) && a.Fecha.Year == year && a.Fecha.Month == month).SumAsync(a => (double)a.Monto);
        var empresa = await _db.Empresas.FirstOrDefaultAsync();
        var inv = CultureInfo.InvariantCulture;
        var lines = new[]
        {
            empresa != null ? empresa.Nombre : "FiscaBT",
            $"Reporte mensual {year}-{month:00}",
            $"Generado: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC",
            "Concepto | Valor",
            $"Periodo | {year}-{month:00}",
            $"Total facturado | {facturas.Sum(f => f.Total).ToString(inv)}",
            $"Total IVA | {facturas.Sum(f => f.Iva).ToString(inv)}",
            $"Total comisiones | {comisiones.Sum(c => c.MontoComision).ToString(inv)}",
            $"Total neto | {comisiones.Sum(c => c.NetoComercio).ToString(inv)}",
            $"Cantidad de facturas | {facturas.Count}",
            $"Cantidad de clientes nuevos | {clientesNuevos}",
            $"Total cobrado | {cobrado.ToString(inv)}",
            $"Total pendiente | {(facturas.Sum(f => f.Total) - cobrado).ToString(inv)}",
            $"Generado en FiscaBT - {DateTime.UtcNow:yyyy-MM-dd}"
        };
        return File(GenerarPdfSimple(lines), "application/pdf", $"reporte-{year}-{month:00}.pdf");
    }

    public static byte[] GenerarPdfSimple(string[] lineas)
    {
        var content = new StringBuilder();
        content.Append("BT /F1 16 Tf 56 780 Td ");
        foreach (var l in lineas) content.Append($"({Pdf(l)}) Tj 0 -24 Td ");
        content.Append("ET");
        var cb = Encoding.ASCII.GetBytes(content.ToString());
        using var ms = new MemoryStream();
        void W(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); }
        var offsets = new List<long>();
        W("%PDF-1.4\n");
        offsets.Add(ms.Position); W("1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n");
        offsets.Add(ms.Position); W("2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n");
        offsets.Add(ms.Position); W("3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</Font<</F1 5 0 R>>>>/Contents 4 0 R>>endobj\n");
        offsets.Add(ms.Position); W($"4 0 obj<</Length {cb.Length}>>stream\n"); ms.Write(cb, 0, cb.Length); W("\nendstream endobj\n");
        offsets.Add(ms.Position); W("5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\n");
        var xref = ms.Position;
        W("xref\n0 6\n0000000000 65535 f \n");
        foreach (var off in offsets) W($"{off:0000000000} 00000 n \n");
        W($"trailer<</Size 6/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF");
        return ms.ToArray();
    }

    [HttpGet("factura/{id}/qr-svg")]
    public async Task<IActionResult> FacturaQrSvg(int id)
    {
        var filas = await ObtenerFilas(null, null, null, null, id);
        var f = filas.FirstOrDefault(); if (f == null) return NotFound();
        var factura = await _db.Facturas.FindAsync(id);
        var payload = $"Folio:{f.Folio}|RFC:{f.Rfc}|Monto:{f.Total}|Fecha:{f.Fecha:yyyy-MM-dd}|UUID:{factura?.FolioFiscal}";
        using var gen = new QRCoder.QRCodeGenerator();
        using var data = gen.CreateQrCode(payload, QRCoder.QRCodeGenerator.ECCLevel.M);
        var sb = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\">");
        var n = data.ModuleMatrix.Count;
        var s = 100.0 / n;
        for (var y = 0; y < n; y++) for (var x = 0; x < n; x++)
            if (data.ModuleMatrix[y][x]) sb.Append($"<rect x=\"{x * s:0.###}\" y=\"{y * s:0.###}\" width=\"{s:0.###}\" height=\"{s:0.###}\"/>");
        sb.Append("</svg>");
        return Content(sb.ToString(), "image/svg+xml");
    }

    [HttpGet("factura/{id}/pdf")]
    public async Task<IActionResult> FacturaPdf(int id)
    {
        var filas = await ObtenerFilas(null, null, null, null, id);
        var fila = filas.FirstOrDefault();
        if (fila == null) return NotFound();
        var emp = await _db.Empresas.FirstOrDefaultAsync();
        var empresaTxt = emp == null ? "FiscaBT" : $"{emp.Nombre} | RFC {emp.Rfc} | {emp.Direccion} | {emp.Telefono} | {emp.Email}" + (string.IsNullOrWhiteSpace(emp.Logo) ? "" : $" | Logo: {emp.Logo}");
        var logo = await _db.ConfigValores.Where(c => c.Clave == "LogoPath").Select(c => c.Valor).FirstOrDefaultAsync() ?? "";
        var firma = await _db.ConfigValores.Where(c => c.Clave == "FirmaPath").Select(c => c.Valor).FirstOrDefaultAsync() ?? "";
        var selloTxt = $"Logo: {(string.IsNullOrWhiteSpace(logo) ? "no configurado" : logo)} | Firma: {(string.IsNullOrWhiteSpace(firma) ? "no configurada" : firma)}";
        var bytes = GenerarPdf(fila, empresaTxt, selloTxt);
        return File(bytes, "application/pdf", $"factura-{fila.Folio}.pdf");
    }

    [HttpGet("factura/{id}/xml-contador")]
    public async Task<IActionResult> FacturaXmlContador(int id)
    {
        var f = await _db.Facturas.Include(x => x.Cliente).FirstOrDefaultAsync(x => x.Id == id);
        if (f == null) return NotFound();
        var emp = await _db.Empresas.FirstOrDefaultAsync();
        var xml = GenerarXmlContador(f, f.Cliente, emp);
        return File(Encoding.UTF8.GetBytes(xml), "application/xml", $"factura-{f.Folio}-contador.xml");
    }

    private static string GenerarXmlContador(FiscaBT.Api.Models.Factura f, FiscaBT.Api.Models.Cliente? c, FiscaBT.Api.Models.Empresa? e)
    {
        static string X(string? s) => System.Security.SecurityElement.Escape(s ?? "") ?? "";
        static string N(decimal d) => d.ToString("F2", CultureInfo.InvariantCulture);
        var fecha = f.Fecha.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.Append("<cfdi:Comprobante xmlns:cfdi=\"http://www.sat.gob.mx/cfd/4\" Version=\"4.0\" ");
        sb.Append($"Folio=\"{X(f.Folio)}\" Fecha=\"{fecha}\" FormaPago=\"{X(f.FormaPago)}\" MetodoPago=\"{X(f.MetodoPago)}\" ");
        sb.Append($"Moneda=\"MXN\" SubTotal=\"{N(f.Subtotal)}\" Total=\"{N(f.Total)}\" TipoDeComprobante=\"I\" Exportacion=\"01\">");
        sb.Append($"<cfdi:Emisor Rfc=\"{X(e?.Rfc)}\" Nombre=\"{X(e?.Nombre)}\" RegimenFiscal=\"601\"/>");
        sb.Append($"<cfdi:Receptor Rfc=\"{X(c?.Rfc)}\" Nombre=\"{X(c?.Nombre)}\" DomicilioFiscal=\"{X(c?.CodigoPostal)}\" RegimenFiscalReceptor=\"{X(c?.RegimenFiscal)}\" UsoCFDI=\"{X(string.IsNullOrWhiteSpace(f.UsoCFDI) ? c?.UsoCFDI : f.UsoCFDI)}\"/>");
        sb.Append("<cfdi:Conceptos><cfdi:Concepto ClaveProdServ=\"84111506\" Cantidad=\"1\" ClaveUnidad=\"E48\" ");
        sb.Append($"Descripcion=\"{X(string.IsNullOrWhiteSpace(f.Descripcion) ? ("Factura " + f.Folio) : f.Descripcion)}\" ValorUnitario=\"{N(f.Subtotal)}\" Importe=\"{N(f.Subtotal)}\">");
        sb.Append($"<cfdi:Impuestos><cfdi:Traslados><cfdi:Traslado Base=\"{N(f.Subtotal)}\" Impuesto=\"002\" TipoFactor=\"Tasa\" TasaOCuota=\"0.160000\" Importe=\"{N(f.Iva)}\"/></cfdi:Traslados></cfdi:Impuestos>");
        sb.Append("</cfdi:Concepto></cfdi:Conceptos>");
        sb.Append($"<cfdi:Impuestos TotalImpuestosTrasladados=\"{N(f.Iva)}\"><cfdi:Traslados><cfdi:Traslado Base=\"{N(f.Subtotal)}\" Impuesto=\"002\" TipoFactor=\"Tasa\" TasaOCuota=\"0.160000\" Importe=\"{N(f.Iva)}\"/></cfdi:Traslados></cfdi:Impuestos>");
        sb.Append("<cfdi:Addenda><Leyenda>NO TIMBRADO - SOLO PARA CONTADOR</Leyenda></cfdi:Addenda>");
        sb.Append("</cfdi:Comprobante>");
        return sb.ToString();
    }

    private static byte[] GenerarXlsx(IReadOnlyList<FilaExport> filas)
    {
        var encabezados = new[] { "Folio", "Fecha", "Cliente", "RFC", "Subtotal", "IVA", "Total", "MDR", "IVA comision", "Neto", "Score Antifraude", "Decision" };
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        sb.Append("<row r=\"1\">");
        for (var c = 0; c < encabezados.Length; c++)
            sb.Append($"<c r=\"{Columna(c)}1\" t=\"inlineStr\"><is><t>{Xml(encabezados[c])}</t></is></c>");
        sb.Append("</row>");
        for (var i = 0; i < filas.Count; i++)
        {
            var f = filas[i];
            var r = i + 2;
            var texto = new[] { f.Folio, f.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), f.Cliente, f.Rfc };
            var numeros = new decimal?[] { f.Subtotal, f.Iva, f.Total, f.Mdr, f.IvaComision, f.Neto, f.Score };
            sb.Append($"<row r=\"{r}\">");
            for (var c = 0; c < texto.Length; c++)
                sb.Append($"<c r=\"{Columna(c)}{r}\" t=\"inlineStr\"><is><t>{Xml(texto[c])}</t></is></c>");
            for (var c = 0; c < numeros.Length; c++)
            {
                if (numeros[c] == null) continue;
                sb.Append($"<c r=\"{Columna(4 + c)}{r}\"><v>{numeros[c]!.Value.ToString(CultureInfo.InvariantCulture)}</v></c>");
            }
            sb.Append($"<c r=\"L{r}\" t=\"inlineStr\"><is><t>{Xml(f.Decision)}</t></is></c>");
            sb.Append("</row>");
        }
        sb.Append("</sheetData></worksheet>");

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Facturas\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            Escribir(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return ms.ToArray();
    }

    private static void Escribir(ZipArchive zip, string nombre, string contenido)
    {
        var entry = zip.CreateEntry(nombre);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(contenido);
    }

    private static string Columna(int i) => ((char)('A' + i)).ToString();
    private static string Xml(string valor) => SecurityElementEscape(valor);
    private static string SecurityElementEscape(string valor) => valor
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&apos;");

    public static byte[] GenerarPdf(FilaExport f, string empresaTxt = "", string selloTxt = "")
    {
        var inv = CultureInfo.InvariantCulture;
        string M(decimal? v) => v?.ToString("0.00", inv) ?? "-";
        var sello = f.EstadoCobro == "Pagada" ? "*** PAGADA ***" : "*** PENDIENTE ***";
        var verifica = string.IsNullOrEmpty(f.FolioFiscal) ? "" : $"/verificar/{f.Folio}-{f.FolioFiscal}";
        var lineas = new[]
        {
            "[ FiscaBT ]",
            string.IsNullOrEmpty(empresaTxt) ? "FiscaBT - Factura" : empresaTxt,
            sello,
            "FiscaBT - Factura",
            $"Folio: {f.Folio}",
            $"Cliente: {f.Cliente}",
            $"RFC: {f.Rfc}",
            $"Email: {(string.IsNullOrEmpty(f.Email) ? "-" : f.Email)}",
            $"Telefono: {(string.IsNullOrEmpty(f.Telefono) ? "-" : f.Telefono)}",
            $"Fecha de emision: {f.Fecha:yyyy-MM-dd}",
            $"Subtotal: {M(f.Subtotal)}",
            $"IVA: {M(f.Iva)}",
            $"Total: {M(f.Total)}",
            $"MDR 3.5%: {M(f.Mdr)}",
            $"IVA comision: {M(f.IvaComision)}",
            $"Neto Comercio: {M(f.Neto)}",
            $"Score Antifraude: {(f.Score?.ToString(inv) ?? "-")}",
            $"Decision: {(string.IsNullOrEmpty(f.Decision) ? "-" : f.Decision)}",
            string.IsNullOrEmpty(selloTxt) ? "Logo/Firma: no configurados" : selloTxt,
            string.IsNullOrEmpty(verifica) ? "Verificacion no disponible" : $"Verifica: {verifica}",
            "Documento generado por FiscaBT",
            "Gracias por su preferencia"
        };
        var qrTexto = string.IsNullOrEmpty(verifica) ? $"Folio:{f.Folio}|RFC:{f.Rfc}|Monto:{f.Total}|Fecha:{f.Fecha:yyyy-MM-dd}" : verifica;
        var qr = new StringBuilder();
        try
        {
            using var gen = new QRCoder.QRCodeGenerator();
            using var data = gen.CreateQrCode(qrTexto, QRCoder.QRCodeGenerator.ECCLevel.M);
            var n = data.ModuleMatrix.Count;
            var mod = 3.0;
            qr.Append(" 1 1 1 rg 430 600 90 90 re f 0 0 0 rg ");
            for (var y = 0; y < n; y++) for (var x = 0; x < n; x++)
                if (data.ModuleMatrix[y][x]) qr.Append($"{430 + x * mod} {600 + (n - y) * mod} {mod} {mod} re f ");
        }
        catch { }
        var content = new StringBuilder();
        content.Append(qr);
        content.Append("BT /F1 20 Tf 56 780 Td ");
        content.Append($"({Pdf(lineas[0])}) Tj ");
        content.Append("/F1 12 Tf ");
        for (var i = 1; i < lineas.Length; i++)
            content.Append($"0 -22 Td ({Pdf(lineas[i])}) Tj ");
        content.Append("ET");
        var contentBytes = Encoding.ASCII.GetBytes(content.ToString());

        using var ms = new MemoryStream();
        void W(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); }
        var offsets = new List<long>();
        W("%PDF-1.4\n");
        offsets.Add(ms.Position); W("1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n");
        offsets.Add(ms.Position); W("2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n");
        offsets.Add(ms.Position); W("3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</Font<</F1 5 0 R>>>>/Contents 4 0 R>>endobj\n");
        offsets.Add(ms.Position); W($"4 0 obj<</Length {contentBytes.Length}>>stream\n"); ms.Write(contentBytes, 0, contentBytes.Length); W("\nendstream endobj\n");
        offsets.Add(ms.Position); W("5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\n");
        var xref = ms.Position;
        W("xref\n0 6\n0000000000 65535 f \n");
        foreach (var off in offsets) W($"{off:0000000000} 00000 n \n");
        W($"trailer<</Size 6/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF");
        return ms.ToArray();
    }

    private static string Pdf(string texto) => texto
        .Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
}
