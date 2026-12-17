using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase19Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase19Tests()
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

    private async Task<(Cliente a, Cliente b)> SembrarAsync()
    {
        var a = new Cliente { Nombre = "CliA", Rfc = "AAA010101AAA", Email = "a@b.com", PortalToken = "token-cliente-a-123" };
        var b = new Cliente { Nombre = "CliB", Rfc = "BBB010101BBB", Email = "b@b.com", PortalToken = "token-cliente-b-456" };
        _db.Clientes.AddRange(a, b);
        await _db.SaveChangesAsync();
        _db.Facturas.Add(new Factura { ClienteId = a.Id, Folio = "F-A1", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = DateTime.Today, EstadoCobro = "Pendiente" });
        _db.Facturas.Add(new Factura { ClienteId = b.Id, Folio = "F-B1", Subtotal = 500m, Iva = 80m, Total = 580m, Fecha = DateTime.Today, EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        return (a, b);
    }

    private static System.Text.Json.JsonElement ValorOk(object r)
    {
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
    }

    [Fact]
    public async Task PortalA_NoVeFacturasDeB()
    {
        var (a, _) = await SembrarAsync();
        var c = new PortalController(_db);
        var d = ValorOk(await c.Ver(a.PortalToken!));
        Assert.Equal("CliA", d.GetProperty("nombre").GetString());
        Assert.Equal(116m, d.GetProperty("saldoPendiente").GetDecimal());
        var folios = d.GetProperty("facturas").EnumerateArray().Select(f => f.GetProperty("Folio").GetString()).ToList();
        Assert.Single(folios);
        Assert.Contains("F-A1", folios);
    }

    [Fact]
    public async Task TokenInvalido_404()
    {
        await SembrarAsync();
        var c = new PortalController(_db);
        Assert.IsType<NotFoundResult>(await c.Ver("token-que-no-existe"));
        Assert.IsType<NotFoundResult>(await c.FacturaPdf("token-que-no-existe", 1));
    }

    [Fact]
    public async Task GenerarToken_EsLargoYAleatorio()
    {
        var t1 = PortalController.GenerarToken();
        var t2 = PortalController.GenerarToken();
        Assert.True(t1.Length >= 40);
        Assert.NotEqual(t1, t2);
    }
}
