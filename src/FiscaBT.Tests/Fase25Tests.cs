using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using System.Diagnostics;
using System.IO.Compression;

namespace FiscaBT.Tests;

public class Fase25Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly string _tmp;

    public Fase25Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        _tmp = Path.Combine(Path.GetTempPath(), "f25-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tmp);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
        try { Directory.Delete(_tmp, true); } catch { }
    }

    private class EnvStub : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public string ApplicationName { get; set; } = "test";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
        public string EnvironmentName { get; set; } = "Test";
        public IFileProvider WebRootFileProvider { get; set; } = null!;
    }

    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var www = Path.Combine(dir.FullName, "src", "FiscaBT.Api", "wwwroot");
            if (Directory.Exists(www)) return www;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("No se encontró wwwroot");
    }

    [Fact]
    public void Pwa_ManifestYServiceWorker()
    {
        var www = Raiz();
        var manifest = File.ReadAllText(Path.Combine(www, "manifest.json"));
        Assert.Contains("start_url", manifest);
        Assert.Contains("FiscaBT", manifest);
        var sw = File.ReadAllText(Path.Combine(www, "sw.js"));
        Assert.Contains("caches", sw);
        Assert.Contains("/api/", sw);
        var html = File.ReadAllText(Path.Combine(www, "index.html"));
        Assert.Contains("manifest.json", html);
        Assert.Contains("instalarAppBtn", html);
        var js = File.ReadAllText(Path.Combine(www, "app.js"));
        Assert.Contains("serviceWorker", js);
        Assert.Contains("instalarAppBtn", js);
    }

    [Fact]
    public void Indices_ExistenEnProgram()
    {
        var dir = new DirectoryInfo(Raiz()).Parent!;
        var prog = File.ReadAllText(Path.Combine(dir.FullName, "Program.cs"));
        Assert.Contains("IX_Facturas_Fecha", prog);
        Assert.Contains("IX_Facturas_ClienteId", prog);
        Assert.Contains("IX_Abonos_FacturaId", prog);
        Assert.Contains("IX_Gastos_Fecha", prog);
    }

    [Fact]
    public async Task Rendimiento_500Facturas_MenosDe2Segundos()
    {
        var c = new Cliente { Nombre = "C25", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        for (int i = 0; i < 500; i++)
            _db.Facturas.Add(new Factura { ClienteId = c.Id, Folio = $"F25-{i:D3}", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = new DateTime(2026, 12, 1).AddDays(i % 28), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var sw = Stopwatch.StartNew();
        var lista = await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.Fecha.Year == 2026 && f.Fecha.Month == 12 && f.ClienteId == c.Id)
            .OrderByDescending(f => f.Fecha).Skip(0).Take(20).ToListAsync();
        sw.Stop();
        Assert.Equal(20, lista.Count);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"Tardo {sw.Elapsed}");
    }

    [Fact]
    public async Task TodoZip_ContieneDbPdfsYExcel()
    {
        var c = new Cliente { Nombre = "C25b", Rfc = "BBB010101BBB", Email = "b@b.com" };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        _db.Facturas.Add(new Factura { ClienteId = c.Id, Folio = "F25-A", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = new DateTime(2026, 12, 3), EstadoCobro = "Pendiente" });
        _db.Facturas.Add(new Factura { ClienteId = c.Id, Folio = "F25-B", Subtotal = 200m, Iva = 32m, Total = 232m, Fecha = new DateTime(2026, 12, 4), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var admin = new AdminController(_db, new EnvStub { ContentRootPath = _tmp, WebRootPath = _tmp });
        admin.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        var r = await admin.TodoZip(2026, 12);
        var archivo = Assert.IsType<FileContentResult>(r);
        using var ms = new MemoryStream(archivo.FileContents);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        var nombres = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains(nombres, n => n.EndsWith(".db"));
        Assert.Contains("pdfs/factura-F25-A.pdf", nombres);
        Assert.Contains("pdfs/factura-F25-B.pdf", nombres);
        Assert.Contains("contabilidad-2026-12.xlsx", nombres);
    }
}
