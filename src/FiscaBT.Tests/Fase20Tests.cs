using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase20Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase20Tests()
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
    public void RateLimit_BloqueaTras100EnUnMinuto()
    {
        var rl = new RateLimitService(100, TimeSpan.FromMinutes(1));
        var ahora = DateTime.UtcNow;
        for (int i = 0; i < 100; i++) Assert.True(rl.Permitir("1.2.3.4", ahora));
        Assert.False(rl.Permitir("1.2.3.4", ahora));
    }

    [Fact]
    public void RateLimit_VentanaNueva_PermiteOtraVez()
    {
        var rl = new RateLimitService(2, TimeSpan.FromMinutes(1));
        var ahora = DateTime.UtcNow;
        Assert.True(rl.Permitir("5.6.7.8", ahora));
        Assert.True(rl.Permitir("5.6.7.8", ahora));
        Assert.False(rl.Permitir("5.6.7.8", ahora));
        Assert.True(rl.Permitir("5.6.7.8", ahora.AddMinutes(2)));
    }

    [Fact]
    public void RateLimit_OtraIp_NoAfectada()
    {
        var rl = new RateLimitService(1, TimeSpan.FromMinutes(1));
        var ahora = DateTime.UtcNow;
        Assert.True(rl.Permitir("1.1.1.1", ahora));
        Assert.True(rl.Permitir("2.2.2.2", ahora));
    }

    [Fact]
    public void Higiene_DetectaHtml()
    {
        Assert.True(Higiene.TieneHtml("<script>alert(1)</script>"));
        Assert.True(Higiene.TieneHtml("hola <b>mundo</b>"));
        Assert.False(Higiene.TieneHtml("Cliente normal 123"));
        Assert.False(Higiene.TieneHtml(null));
    }

    [Fact]
    public async Task Post_ClienteConScript_BadRequest()
    {
        var c = new ClientesController(_db);
        var r = await c.Post(new Cliente { Nombre = "<script>alert(1)</script>", Rfc = "AAA010101AAA", Email = "a@b.com" });
        Assert.IsType<BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Post_ConceptoConHtml_BadRequest()
    {
        var c = new ConceptosController(_db);
        var r = await c.Post(new Concepto { Nombre = "Renta <img>", Descripcion = "x", Precio = 1m, Iva = 16m, Activo = true });
        Assert.IsType<BadRequestObjectResult>(r);
    }
}
