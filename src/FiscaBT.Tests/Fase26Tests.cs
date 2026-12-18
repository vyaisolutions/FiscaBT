using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FiscaBT.Tests;

public class Fase26Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase26Tests()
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

    private static IConfiguration Cfg(params (string k, string v)[] vals)
    {
        var dict = vals.ToDictionary(x => x.k, x => (string?)x.v);
        return new ConfigurationBuilder().AddInMemoryCollection(dict!).Build();
    }

    private async Task<(Cliente cli, Factura fac, string token)> SembrarAsync()
    {
        var cli = new Cliente { Nombre = "Pago26", Rfc = "PAG260101AA1", Email = "p26@t.mx" };
        _db.Clientes.Add(cli);
        await _db.SaveChangesAsync();
        var fac = new Factura { ClienteId = cli.Id, Folio = "P26-1", Subtotal = 1000m, Iva = 160m, Total = 1160m };
        _db.Facturas.Add(fac);
        await _db.SaveChangesAsync();
        var token = "tok26-" + Guid.NewGuid().ToString("N");
        _db.LinksCobro.Add(new LinkCobro { FacturaId = fac.Id, Token = token, Expira = DateTime.UtcNow.AddDays(7) });
        await _db.SaveChangesAsync();
        return (cli, fac, token);
    }

    private Task ModoAsync(string modo)
    {
        _db.ConfigValores.Add(new ConfigValor { Clave = "ModoPago", Valor = modo });
        return _db.SaveChangesAsync();
    }

    [Fact]
    public async Task SinKeys_RespondeNoConfigurado()
    {
        var (_, _, token) = await SembrarAsync();
        await ModoAsync("prueba");
        var c = new CobroController(_db, Cfg());
        var bad = Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await c.PagarTarjeta(token, new CobroController.PagoLinkDto(null, null)));
        Assert.Contains("no configurados", bad.Value!.ToString());
    }

    [Fact]
    public async Task ModoManual_BloqueaTarjeta()
    {
        var (_, _, token) = await SembrarAsync();
        var c = new CobroController(_db, Cfg(("STRIPE_SECRET_KEY", "sk_test_falso")));
        var bad = Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await c.PagarTarjeta(token, new CobroController.PagoLinkDto(null, null)));
        Assert.Contains("prueba", bad.Value!.ToString());
    }

    [Fact]
    public async Task ModoLive_Bloqueado()
    {
        var (_, _, token) = await SembrarAsync();
        var c = new CobroController(_db, Cfg(("STRIPE_SECRET_KEY", "sk_test_falso"), ("MODO_PAGO", "live")));
        var bad = Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await c.PagarTarjeta(token, new CobroController.PagoLinkDto(null, null)));
        Assert.Contains("live", bad.Value!.ToString());
    }

    [Fact]
    public async Task ModoPrueba_CreaAbonoSimulado()
    {
        var (_, fac, token) = await SembrarAsync();
        await ModoAsync("prueba");
        var c = new CobroController(_db, Cfg(("STRIPE_SECRET_KEY", "sk_test_falso")));
        Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await c.PagarTarjeta(token, new CobroController.PagoLinkDto(160m, null)));
        Assert.Equal(1, await _db.Abonos.CountAsync(a => a.FacturaId == fac.Id));
        Assert.Equal("Tarjeta (prueba)", (await _db.Abonos.FirstAsync(a => a.FacturaId == fac.Id)).Metodo);
        Assert.True(await _db.Auditoria.AnyAsync(a => a.Accion == "PAGO_TARJETA_SIMULADO"));
        Assert.Equal("Parcial", (await _db.Facturas.FindAsync(fac.Id))!.EstadoCobro);
    }

    [Fact]
    public async Task Sobrepago_BloqueadoEnTarjeta()
    {
        var (_, _, token) = await SembrarAsync();
        await ModoAsync("prueba");
        var c = new CobroController(_db, Cfg(("MERCADO_PAGO_TOKEN", "mp_test_falso")));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await c.PagarTarjeta(token, new CobroController.PagoLinkDto(99999m, null)));
        Assert.Equal(0, await _db.Abonos.CountAsync());
    }

    [Fact]
    public async Task ConfigPagos_RechazaLiveYAceptaPrueba()
    {
        var admin = new AdminController(_db);
        var mal = await admin.GuardarConfigPagos(new AdminController.PagosDto("live"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(mal);
        var ok = await admin.GuardarConfigPagos(new AdminController.PagosDto("prueba"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(ok);
        var get = await admin.ConfigPagos();
        var getOk = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(get);
        Assert.Contains("prueba", getOk.Value!.ToString());
    }
}

