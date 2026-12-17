using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FiscaBT.Tests;

public class Fase12Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly int _cliId;

    public Fase12Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        var cli = new Cliente { Nombre = "Cliente F12", Rfc = "F12X010101AAA", Email = "f12@test.com", Telefono = "5512345678" };
        _db.Clientes.Add(cli);
        _db.SaveChanges();
        _cliId = cli.Id;
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    private FacturasController NuevoFacturas()
    {
        var c = new FacturasController(_db);
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Email, "admin@test.com") }, "test"));
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    [Fact]
    public async Task SiguienteFolio_RellenaHuecosSinRepetir()
    {
        var c = NuevoFacturas();
        _db.Facturas.AddRange(
            new Factura { ClienteId = _cliId, Folio = "F-001", Subtotal = 100m, Total = 116m, Fecha = DateTime.UtcNow },
            new Factura { ClienteId = _cliId, Folio = "F-003", Subtotal = 100m, Total = 116m, Fecha = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        var r = await c.SiguienteFolio(_cliId);
        var ok = Assert.IsType<OkObjectResult>(r);
        Assert.Equal("F-002", ok.Value!.GetType().GetProperty("folio")!.GetValue(ok.Value));
        _db.Facturas.Add(new Factura { ClienteId = _cliId, Folio = "F-002", Subtotal = 100m, Total = 116m, Fecha = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        var r2 = await c.SiguienteFolio(_cliId);
        Assert.Equal("F-004", ((OkObjectResult)r2).Value!.GetType().GetProperty("folio")!.GetValue(((OkObjectResult)r2).Value));
    }

    [Fact]
    public async Task Put_RecalculaIvaTotalComisionYAudita()
    {
        var c = NuevoFacturas();
        var f = new Factura { ClienteId = _cliId, Folio = "F-010", Subtotal = 1000m, Iva = 160m, Total = 1160m, Fecha = DateTime.UtcNow };
        _db.Facturas.Add(f);
        await _db.SaveChangesAsync();
        _db.Comisiones.Add(new Comision { FacturaId = f.Id, TotalFactura = 1160m, MontoComision = 40.60m, IvaComision = 6.50m, NetoComercio = 1112.90m });
        await _db.SaveChangesAsync();
        f.Subtotal = 2000m;
        var r = await c.Put(f.Id, f);
        Assert.IsType<NoContentResult>(r);
        var leida = await _db.Facturas.FindAsync(f.Id);
        Assert.Equal(320m, leida!.Iva);
        Assert.Equal(2320m, leida.Total);
        var com = await _db.Comisiones.SingleAsync(x => x.FacturaId == f.Id);
        Assert.Equal(81.20m, com.MontoComision);
        Assert.True(await _db.Auditoria.AnyAsync(a => a.Accion == "EDITAR_FACTURA"));
    }

    private sealed class EnvPrueba : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "fisca-uploads-test");
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ApplicationName { get; set; } = "test";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Test";
    }

    private static IFormFile ArchivoPrueba(string nombre, long largo)
    {
        var ms = new MemoryStream(new byte[10]);
        return new FormFile(ms, 0, largo, "archivo", nombre);
    }

    [Fact]
    public async Task Subir_RechazaExeYSobretamano()
    {
        var env = new EnvPrueba();
        Directory.CreateDirectory(Path.Combine(env.WebRootPath, "uploads"));
        var c = new ExtrasController(_db, env);
        var r1 = await c.Subir("Factura", 1, ArchivoPrueba("virus.exe", 10));
        Assert.IsType<BadRequestObjectResult>(r1);
        var r2 = await c.Subir("Factura", 1, ArchivoPrueba("grande.pdf", 6 * 1024 * 1024));
        Assert.IsType<BadRequestObjectResult>(r2);
    }

    [Fact]
    public async Task Busqueda_IncluyePagosYNotas()
    {
        var f = new Factura { ClienteId = _cliId, Folio = "F-020", Subtotal = 100m, Total = 116m, Fecha = DateTime.UtcNow };
        _db.Facturas.Add(f);
        await _db.SaveChangesAsync();
        _db.Abonos.Add(new Abono { FacturaId = f.Id, Monto = 50m, Metodo = "Efectivo" });
        _db.Comentarios.Add(new Comentario { EntidadTipo = "Factura", EntidadId = f.Id, Texto = "nota de prueba", Usuario = "admin@test.com" });
        await _db.SaveChangesAsync();
        var r = await new BusquedaController(_db).Get("F-020");
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.NotEmpty(doc.RootElement.GetProperty("pagos").EnumerateArray().ToList());
        Assert.NotEmpty(doc.RootElement.GetProperty("notas").EnumerateArray().ToList());
    }
}
