using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FiscaBT.Tests;

public class Fase21Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly IConfiguration _cfg = new ConfigurationBuilder().Build();

    public Fase21Tests()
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

    private async Task<Factura> NuevaFacturaAsync(decimal total = 1160m)
    {
        var c = new Cliente { Nombre = "C21", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        var f = new Factura { ClienteId = c.Id, Folio = $"F21-{Guid.NewGuid():N}".Substring(0, 12), Subtotal = 1000m, Iva = 160m, Total = total, Fecha = DateTime.Today, EstadoCobro = "Pendiente" };
        _db.Facturas.Add(f);
        await _db.SaveChangesAsync();
        return f;
    }

    private static CobroController ConContexto(FiscaDbContext db, IConfiguration cfg)
    {
        var c = new CobroController(db, cfg);
        c.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext()
        };
        return c;
    }

    private static System.Text.Json.JsonElement ValorOk(object r)
    {
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
    }

    [Fact]
    public async Task LinkExpirado_404()
    {
        var f = await NuevaFacturaAsync();
        _db.LinksCobro.Add(new LinkCobro { FacturaId = f.Id, Token = "expirado-123", Expira = DateTime.UtcNow.AddDays(-1) });
        await _db.SaveChangesAsync();
        var c = ConContexto(_db, _cfg);
        Assert.IsType<NotFoundResult>(await c.Ver("expirado-123"));
        Assert.IsType<NotFoundResult>(await c.MarcarPagado("expirado-123", new CobroController.PagoLinkDto(null, null)));
        Assert.IsType<NotFoundResult>(await c.Ver("no-existe"));
    }

    [Fact]
    public async Task PagoDesdeLink_CreaAbonoCorrecto()
    {
        var f = await NuevaFacturaAsync();
        var c = ConContexto(_db, _cfg);
        var link = ValorOk(await c.CrearLink(f.Id));
        var token = link.GetProperty("token").GetString()!;
        var ver = ValorOk(await c.Ver(token));
        Assert.Equal(f.Folio, ver.GetProperty("folio").GetString());
        Assert.Equal(1160m, ver.GetProperty("saldo").GetDecimal());
        var pago = ValorOk(await c.MarcarPagado(token, new CobroController.PagoLinkDto(600m, "Transferencia")));
        Assert.True(pago.GetProperty("pagado").GetBoolean());
        Assert.Equal("Parcial", (await _db.Facturas.FindAsync(f.Id))!.EstadoCobro);
        var pago2 = ValorOk(await c.MarcarPagado(token, new CobroController.PagoLinkDto(null, null)));
        Assert.Equal(0m, pago2.GetProperty("saldoRestante").GetDecimal());
        Assert.Equal("Pagada", (await _db.Facturas.FindAsync(f.Id))!.EstadoCobro);
        Assert.True(await _db.Auditoria.AnyAsync(a => a.Accion == "PAGO_LINK"));
    }

    [Fact]
    public async Task PagoDesdeLink_NoDejaSobrepago()
    {
        var f = await NuevaFacturaAsync();
        var c = ConContexto(_db, _cfg);
        var link = ValorOk(await c.CrearLink(f.Id));
        var token = link.GetProperty("token").GetString()!;
        Assert.IsType<BadRequestObjectResult>(await c.MarcarPagado(token, new CobroController.PagoLinkDto(99999m, "Efectivo")));
    }

    [Fact]
    public async Task LinkA_NoMuestraFacturaB()
    {
        var fa = await NuevaFacturaAsync();
        var fb = await NuevaFacturaAsync();
        var c = ConContexto(_db, _cfg);
        var link = ValorOk(await c.CrearLink(fa.Id));
        var ver = ValorOk(await c.Ver(link.GetProperty("token").GetString()!));
        Assert.Equal(fa.Folio, ver.GetProperty("folio").GetString());
        Assert.NotEqual(fb.Folio, ver.GetProperty("folio").GetString());
    }
}
