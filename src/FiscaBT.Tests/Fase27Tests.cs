using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase27Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase27Tests()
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

    private static Cliente Base(string rfc = "SAAA010101AAA") => new()
    {
        Nombre = "Sat27", Rfc = rfc, Email = "s27@t.mx", Telefono = "8111111111",
        RegimenFiscal = "612", UsoCFDI = "G03", CodigoPostal = "64000"
    };

    [Fact]
    public async Task Cliente_RfcInvalido_400()
    {
        var c = new ClientesController(_db);
        var cli = Base("X");
        var r = await c.Post(cli);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Cliente_RegimenInvalido_400()
    {
        var c = new ClientesController(_db);
        var cli = Base(); cli.RegimenFiscal = "ABC";
        var r = await c.Post(cli);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Cliente_CpInvalido_400()
    {
        var c = new ClientesController(_db);
        var cli = Base(); cli.CodigoPostal = "64";
        var r = await c.Post(cli);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Cliente_UsoCfdiInvalido_400()
    {
        var c = new ClientesController(_db);
        var cli = Base(); cli.UsoCFDI = "ZZ9";
        var r = await c.Post(cli);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r.Result);
    }

    private async Task<int> SembrarClienteAsync()
    {
        var c = new ClientesController(_db);
        var r = await c.Post(Base());
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedAtActionResult>(r.Result);
        return ((Cliente)ok.Value!).Id;
    }

    [Fact]
    public async Task Factura_MetodoInvalido_400()
    {
        var id = await SembrarClienteAsync();
        var f = new FacturasController(_db);
        var r = await f.Post(new Factura { ClienteId = id, Folio = "S27-1", Subtotal = 100m, MetodoPago = "XXX" });
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Factura_HeredaUsoCfdiDelCliente()
    {
        var id = await SembrarClienteAsync();
        var f = new FacturasController(_db);
        var r = await f.Post(new Factura { ClienteId = id, Folio = "S27-2", Subtotal = 100m });
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedAtActionResult>(r.Result);
        var creada = (Factura)ok.Value!;
        Assert.Equal("G03", creada.UsoCFDI);
        Assert.Equal("PUE", creada.MetodoPago);
        Assert.Equal("03", creada.FormaPago);
    }

    [Fact]
    public async Task Xml_ContieneFolioTotalYLeyenda()
    {
        var id = await SembrarClienteAsync();
        var f = new FacturasController(_db);
        var r = await f.Post(new Factura { ClienteId = id, Folio = "S27-3", Subtotal = 1000m });
        var creada = (Factura)Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedAtActionResult>(r.Result).Value!;
        var e = new ExportacionesController(_db);
        var xr = await e.FacturaXmlContador(creada.Id);
        var file = Assert.IsType<Microsoft.AspNetCore.Mvc.FileContentResult>(xr);
        var txt = System.Text.Encoding.UTF8.GetString(file.FileContents);
        Assert.Contains("S27-3", txt);
        Assert.Contains(creada.Total.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), txt);
        Assert.Contains("NO TIMBRADO - SOLO PARA CONTADOR", txt);
        Assert.Contains("http://www.sat.gob.mx/cfd/4", txt);
    }
}
