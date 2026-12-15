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

    private record FilaExport(string Folio, DateTime Fecha, string Cliente, string Rfc, decimal Subtotal, decimal Iva, decimal Total, decimal? Mdr, decimal? IvaComision, decimal? Neto, int? Score, string Decision);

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
                af?.Score, af?.Decision ?? "");
        }).ToList();
    }

    [HttpGet("facturas-excel")]
    public async Task<IActionResult> FacturasExcel(string? buscar, DateTime? desde, DateTime? hasta, string? decision)
    {
        var filas = await ObtenerFilas(buscar, desde, hasta, decision);
        var bytes = GenerarXlsx(filas);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"facturas-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
    }

    [HttpGet("factura/{id}/pdf")]
    public async Task<IActionResult> FacturaPdf(int id)
    {
        var filas = await ObtenerFilas(null, null, null, null, id);
        var fila = filas.FirstOrDefault();
        if (fila == null) return NotFound();
        var bytes = GenerarPdf(fila);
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

    private static byte[] GenerarPdf(FilaExport f)
    {
        var inv = CultureInfo.InvariantCulture;
        string M(decimal? v) => v?.ToString("0.00", inv) ?? "-";
        var lineas = new[]
        {
            "FiscaBT - Factura",
            $"Folio: {f.Folio}",
            $"Cliente: {f.Cliente}",
            $"RFC: {f.Rfc}",
            $"Fecha: {f.Fecha:yyyy-MM-dd}",
            $"Subtotal: {M(f.Subtotal)}",
            $"IVA: {M(f.Iva)}",
            $"Total: {M(f.Total)}",
            $"MDR 3.5%: {M(f.Mdr)}",
            $"IVA comision: {M(f.IvaComision)}",
            $"Neto Comercio: {M(f.Neto)}",
            $"Score Antifraude: {(f.Score?.ToString(inv) ?? "-")}",
            $"Decision: {(string.IsNullOrEmpty(f.Decision) ? "-" : f.Decision)}"
        };
        var content = new StringBuilder();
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
