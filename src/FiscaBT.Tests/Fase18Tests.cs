using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;

namespace FiscaBT.Tests;

public class Fase18Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase18Tests()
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

    [Fact]
    public async Task Cierre_BloqueaEdicionYBorrar()
    {
        var cli = new Cliente { Nombre = "C18", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(cli);
        await _db.SaveChangesAsync();
        var f = new Factura { ClienteId = cli.Id, Folio = "F-181", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = new DateTime(2026, 12, 5) };
        _db.Facturas.Add(f);
        await _db.SaveChangesAsync();
        _db.MesesCerrados.Add(new MesCerrado { Anio = 2026, Mes = 12, CerradoPor = "admin" });
        await _db.SaveChangesAsync();
        var c = new FacturasController(_db);
        var edit = new Factura { Id = f.Id, ClienteId = cli.Id, Folio = "F-181", Subtotal = 200m, Fecha = new DateTime(2026, 12, 5) };
        Assert.IsType<BadRequestObjectResult>(await c.Put(f.Id, edit));
        Assert.IsType<BadRequestObjectResult>(await c.Delete(f.Id));
    }

    [Fact]
    public async Task Reabrir_SinConfirmacion_Rechaza()
    {
        _db.MesesCerrados.Add(new MesCerrado { Anio = 2026, Mes = 11, CerradoPor = "admin" });
        await _db.SaveChangesAsync();
        var c = new ContabilidadController(_db);
        var r = await c.ReabrirMes(new ContabilidadController.ReabrirDto(2026, 11, null));
        Assert.IsType<BadRequestObjectResult>(r);
        Assert.True(await _db.MesesCerrados.AnyAsync(m => m.Anio == 2026 && m.Mes == 11));
    }

    [Fact]
    public async Task Categoria_Invalida_BadRequest()
    {
        var p = new Proveedor { Nombre = "P", Rfc = "XAXX010101000", Email = "p@t.com" };
        _db.Proveedores.Add(p);
        await _db.SaveChangesAsync();
        var c = new ProveedoresGastosController(_db);
        var r = await c.CrearGasto(new Gasto { ProveedorId = p.Id, Concepto = "X", Monto = 10m, Categoria = "Servicios", MetodoPago = "Efectivo" });
        Assert.IsType<BadRequestObjectResult>(r);
        var ok = await c.CrearGasto(new Gasto { ProveedorId = p.Id, Concepto = "Y", Monto = 10m, Categoria = "luz", MetodoPago = "Efectivo" });
        Assert.IsType<OkObjectResult>(ok);
    }

    [Fact]
    public void ExcelContador_Tiene3Hojas()
    {
        var bytes = ContabilidadController.GenerarXlsx(
            new List<string[]> { new[] { "Periodo", "2026-12" } },
            new List<string[]> { new[] { "F-1", "2026-12-01", "Cli", "100.00", "16.00", "116.00", "Pendiente" } },
            new List<string[]> { new[] { "2026-12-02", "Prov", "Renta", "500.00", "Renta", "Pendiente" } });
        using var ms = new MemoryStream(bytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        var nombres = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("xl/worksheets/sheet1.xml", nombres);
        Assert.Contains("xl/worksheets/sheet2.xml", nombres);
        Assert.Contains("xl/worksheets/sheet3.xml", nombres);
        using var r = new StreamReader(zip.GetEntry("xl/workbook.xml")!.Open());
        var wb = r.ReadToEnd();
        Assert.Contains("Resumen", wb);
        Assert.Contains("Facturas", wb);
        Assert.Contains("Gastos", wb);
    }
}
