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

    private record FilaExport(string Folio, DateTime Fecha, string Cliente, string Rfc, decimal Subtotal, decimal Iva, decimal Total, decimal? Mdr, decimal? IvaComision, decimal? Neto, int? Score, string Decision, string Email = "", string Telefono = "");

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
                af?.Score, af?.Decision ?? "", f.Cliente?.Email ?? "", f.Cliente?.Telefono ?? "");
        }).ToList();
    }

    [HttpGet("facturas-excel")]
    public async Task<IActionResult> FacturasExcel(string? buscar, DateTime? desde, DateTime? hasta, string? decision)
    {
        var filas = await ObtenerFilas(buscar, desde, hasta, decision);
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_EXCEL",
            Detalle = $"Facturas exportadas: {filas.Count}",
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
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
        var pagos = await _db.Facturas.Where(f => f.EstadoCobro == "Pagada")
            .Select(f => new[] { f.Folio, (f.FechaPago != null ? f.FechaPago.Value.ToString("yyyy-MM-dd") : ""), f.Total.ToString(CultureInfo.InvariantCulture), f.EstadoCobro })
            .ToListAsync();
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_RESPALDO_COMPLETO",
            Detalle = "Excel 3 hojas",
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            Cuando = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return File(GenerarXlsxRespaldo(clientes, facturaRows, pagos), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"respaldo-completo-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
    }

    private static byte[] GenerarXlsxRespaldo(List<string[]> clientes, List<string[]> facturas, List<string[]> pagos)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet3.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Clientes\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Facturas\" sheetId=\"2\" r:id=\"rId2\"/><sheet name=\"Pagos\" sheetId=\"3\" r:id=\"rId3\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet3.xml\"/></Relationships>");
            Escribir(zip, "xl/worksheets/sheet1.xml", Hoja(new[] { "Id", "Nombre", "RFC", "Email", "Telefono", "Notas" }, clientes));
            Escribir(zip, "xl/worksheets/sheet2.xml", Hoja(new[] { "Folio", "Fecha", "Cliente", "RFC", "Total" }, facturas));
            Escribir(zip, "xl/worksheets/sheet3.xml", Hoja(new[] { "Folio", "FechaPago", "Total", "EstadoCobro" }, pagos));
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
        _db.Auditoria.Add(new FiscaBT.Api.Models.Auditoria
        {
            Quien = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "desconocido",
            Accion = "EXPORTAR_REPORTE_MENSUAL",
            Detalle = $"Reporte {year}-{month:00}",
            Ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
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
            ("Cantidad de clientes nuevos", clientesNuevos.ToString(CultureInfo.InvariantCulture))
        };
        return File(GenerarXlsxPares(pares), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reporte-{year}-{month:00}.xlsx");
    }

    private static byte[] GenerarXlsxPares(List<(string Concepto, string Valor)> pares)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        sb.Append("<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Concepto</t></is></c><c r=\"B1\" t=\"inlineStr\"><is><t>Valor</t></is></c></row>");
        for (var i = 0; i < pares.Count; i++)
            sb.Append($"<row r=\"{i + 2}\"><c r=\"A{i + 2}\" t=\"inlineStr\"><is><t>{SecurityElementEscape(pares[i].Concepto)}</t></is></c><c r=\"B{i + 2}\" t=\"inlineStr\"><is><t>{SecurityElementEscape(pares[i].Valor)}</t></is></c></row>");
        sb.Append("</sheetData></worksheet>");
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Escribir(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Escribir(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Escribir(zip, "xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Reporte\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Escribir(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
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
        var empresa = await _db.Empresas.FirstOrDefaultAsync();
        var lines = new[]
        {
            empresa != null ? empresa.Nombre : "FiscaBT",
            $"Reporte mensual {year}-{month:00}",
            $"Total facturado: {facturas.Sum(f => f.Total)}",
            $"Cantidad de facturas: {facturas.Count}",
            "Gracias por su preferencia"
        };
        return File(GenerarPdfSimple(lines), "application/pdf", $"reporte-{year}-{month:00}.pdf");
    }

    private static byte[] GenerarPdfSimple(string[] lineas)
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
        var empresaTxt = emp == null ? "" : $"{emp.Nombre} | RFC {emp.Rfc} | {emp.Direccion} | {emp.Telefono} | {emp.Email}";
        var bytes = GenerarPdf(fila, empresaTxt);
        return File(bytes, "application/pdf", $"factura-{fila.Folio}.pdf");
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

    private static byte[] GenerarPdf(FilaExport f, string empresaTxt = "")
    {
        var inv = CultureInfo.InvariantCulture;
        string M(decimal? v) => v?.ToString("0.00", inv) ?? "-";
        var lineas = new[]
        {
            "[ FiscaBT ]",
            string.IsNullOrEmpty(empresaTxt) ? "FiscaBT - Factura" : empresaTxt,
            "FiscaBT - Factura",
            $"Folio: {f.Folio}",
            $"Cliente: {f.Cliente}",
            $"RFC: {f.Rfc}",
            $"Email: {(string.IsNullOrEmpty(f.Email) ? "-" : f.Email)}",
            $"Telefono: {(string.IsNullOrEmpty(f.Telefono) ? "-" : f.Telefono)}",
            $"Fecha: {f.Fecha:yyyy-MM-dd}",
            $"Subtotal: {M(f.Subtotal)}",
            $"IVA: {M(f.Iva)}",
            $"Total: {M(f.Total)}",
            $"MDR 3.5%: {M(f.Mdr)}",
            $"IVA comision: {M(f.IvaComision)}",
            $"Neto Comercio: {M(f.Neto)}",
            $"Score Antifraude: {(f.Score?.ToString(inv) ?? "-")}",
            $"Decision: {(string.IsNullOrEmpty(f.Decision) ? "-" : f.Decision)}",
            "Gracias por su preferencia"
        };
        var qrTexto = $"Folio:{f.Folio}|RFC:{f.Rfc}|Monto:{f.Total}|Fecha:{f.Fecha:yyyy-MM-dd}";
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
