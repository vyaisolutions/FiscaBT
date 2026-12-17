using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace FiscaBT.Tests;

public class Fase22Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase22Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    private static string PdfTexto(byte[] pdf)
    {
        var s = Encoding.ASCII.GetString(pdf);
        return s.Replace("\\(", "(").Replace("\\)", ")");
    }

    [Fact]
    public void Pdf_IncluyeQrVerificacionYSelloPagada()
    {
        var fila = new ExportacionesController.FilaExport("F-221", new DateTime(2026, 12, 5),
            "Cliente 22", "AAA010101AAA", 1000m, 160m, 1160m, 40.60m, 6.50m, 1112.90m,
            20, "APROBADA", "c@c.com", "123", "fiscal-abc-123", "Pagada");
        var txt = PdfTexto(ExportacionesController.GenerarPdf(fila, "Mi Empresa", "Logo: /uploads/logo.png"));
        Assert.Contains("/verificar/F-221-fiscal-abc-123", txt);
        Assert.Contains("PAGADA", txt);
        Assert.Contains("Documento generado por FiscaBT", txt);
        Assert.Contains("Fecha de emision", txt);
    }

    [Fact]
    public void Pdf_Pendiente_SelloPendiente()
    {
        var fila = new ExportacionesController.FilaExport("F-222", new DateTime(2026, 12, 5),
            "Cliente 22", "AAA010101AAA", 1000m, 160m, 1160m, null, null, null,
            null, "", "", "", "fiscal-xyz", "Pendiente");
        var txt = PdfTexto(ExportacionesController.GenerarPdf(fila));
        Assert.Contains("PENDIENTE", txt);
        Assert.DoesNotContain("*** PAGADA ***", txt);
    }

    [Fact]
    public async Task Verificar_CodigoValido_SinRfcCompleto()
    {
        var c = new Cliente { Nombre = "Cli22", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        _db.Facturas.Add(new Factura
        {
            ClienteId = c.Id, Folio = "F-223", Subtotal = 100m, Iva = 16m, Total = 116m,
            Fecha = new DateTime(2026, 12, 5), FolioFiscal = "12345678-1234-1234-1234-123456789012", EstadoCobro = "Pendiente"
        });
        await _db.SaveChangesAsync();
        var p = new PortalController(_db);
        var ok = Assert.IsType<OkObjectResult>(await p.Verificar("F-223-12345678-1234-1234-1234-123456789012"));
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        var d = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
        Assert.Equal("Cli22", d.GetProperty("cliente").GetString());
        Assert.Equal("AAA0***", d.GetProperty("rfcCorto").GetString());
        Assert.False(d.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Verificar_TokenMal_404()
    {
        var p = new PortalController(_db);
        Assert.IsType<NotFoundResult>(await p.Verificar("F-223-fiscal-que-no-existe"));
        Assert.IsType<NotFoundResult>(await p.Verificar("corto"));
    }
}
