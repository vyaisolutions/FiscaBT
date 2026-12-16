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
