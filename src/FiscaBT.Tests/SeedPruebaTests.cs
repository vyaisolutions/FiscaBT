using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class SeedPruebaTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public SeedPruebaTests()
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

    private AdminController Nuevo() => new(_db)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    [Fact]
    public async Task Seed_CreaDatosYNoDuplica()
    {
        var r1 = await Nuevo().SeedPrueba();
        Assert.IsType<OkObjectResult>(r1);
        Assert.Equal(3, await _db.Proveedores.CountAsync());
        Assert.Equal(3, await _db.Clientes.CountAsync());
        Assert.Equal(3, await _db.Facturas.CountAsync());
        Assert.Equal(3, await _db.Gastos.CountAsync());
        Assert.Equal(1, await _db.Abonos.CountAsync());
        Assert.Equal(5800m, (await _db.Facturas.SingleAsync(f => f.Folio == "PRUEBA-002")).Total);

        var r2 = await Nuevo().SeedPrueba();
        Assert.IsType<OkObjectResult>(r2);
        Assert.Equal(3, await _db.Clientes.CountAsync());
        Assert.Equal(3, await _db.Facturas.CountAsync());
    }

    [Fact]
    public async Task LimpiarF004F005_SoloBorraEsos()
    {
        var real = new Cliente { Nombre = "Cliente Real SA", Rfc = "CREA260101ZZZ", Email = "real@test.com" };
        _db.Clientes.Add(real);
        await _db.SaveChangesAsync();
        var don = new Cliente { Nombre = "Donaldo gonzales", Rfc = "GODL260101AAA", Email = "d@test.com" };
        _db.Clientes.Add(don);
        await _db.SaveChangesAsync();
        _db.Facturas.AddRange(
            new Factura { ClienteId = don.Id, Folio = "F-004", Subtotal = 1000m, Total = 1160m, Fecha = new DateTime(2026, 12, 5) },
            new Factura { ClienteId = don.Id, Folio = "F-005", Subtotal = 1000m, Total = 1160m, Fecha = new DateTime(2026, 12, 6) },
            new Factura { ClienteId = real.Id, Folio = "F-100", Subtotal = 500m, Total = 580m, Fecha = new DateTime(2026, 12, 7) });
        await _db.SaveChangesAsync();
        var c = Nuevo();
        var r = await c.LimpiarF004F005();
        Assert.IsType<OkObjectResult>(r);
        Assert.Single(await _db.Facturas.ToListAsync());
        Assert.Single(await _db.Facturas.Where(f => f.Folio == "F-100").ToListAsync());
        Assert.Single(await _db.Clientes.ToListAsync());
        var r2 = await c.LimpiarF004F005();
        Assert.IsType<OkObjectResult>(r2);
        Assert.Single(await _db.Facturas.ToListAsync());
    }

    [Fact]
    public async Task Borrar_SoloBorraPrueba()
    {
        var real = new Cliente { Nombre = "Cliente Real SA", Rfc = "CREA260101ZZZ", Email = "real@test.com" };
        _db.Clientes.Add(real);
        await _db.SaveChangesAsync();
        await Nuevo().SeedPrueba();
        var r = await Nuevo().BorrarDatosPrueba();
        Assert.IsType<OkObjectResult>(r);
        Assert.Equal(1, await _db.Clientes.CountAsync());
        Assert.Equal("Cliente Real SA", (await _db.Clientes.SingleAsync()).Nombre);
        Assert.Equal(0, await _db.Facturas.CountAsync());
        Assert.Equal(0, await _db.Proveedores.CountAsync());
        Assert.Equal(0, await _db.Gastos.CountAsync());
    }
}
