using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase28Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase28Tests()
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
        _conn.Close();
        _conn.Dispose();
    }

    [Fact]
    public async Task Regional_DefaultEsMxn()
    {
        var a = new AdminController(_db);
        var r = await a.ConfigRegional();
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(r);
        Assert.Contains("es", ok.Value!.ToString());
        Assert.Contains("MXN", ok.Value!.ToString());
    }

    [Fact]
    public async Task Regional_IdiomaInvalido_400()
    {
        var a = new AdminController(_db);
        var r = await a.GuardarConfigRegional(new AdminController.RegionalDto("fr", "MXN"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task Regional_MonedaInvalida_400()
    {
        var a = new AdminController(_db);
        var r = await a.GuardarConfigRegional(new AdminController.RegionalDto("es", "EUR"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task Regional_GuardaYLeeEnUsd()
    {
        var a = new AdminController(_db);
        var g = await a.GuardarConfigRegional(new AdminController.RegionalDto("en", "USD"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(g);
        var r = await a.ConfigRegional();
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(r);
        Assert.Contains("en", ok.Value!.ToString());
        Assert.Contains("USD", ok.Value!.ToString());
        Assert.True(await _db.Auditoria.AnyAsync(x => x.Accion == "GUARDAR_REGIONAL"));
    }
}
