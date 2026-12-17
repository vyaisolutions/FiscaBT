using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase15Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase15Tests()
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

    private static Pagina<T> PaginaDe<T>(ActionResult<Pagina<T>> r)
    {
        if (r.Value != null) return r.Value;
        return Assert.IsType<Pagina<T>>(Assert.IsType<OkObjectResult>(r.Result).Value);
    }

    [Fact]
    public async Task Post_ClienteSinNombre_BadRequest()
    {
        var c = new ClientesController(_db);
        var r = await c.Post(new Cliente { Nombre = " ", Rfc = "AAA010101AAA", Email = "a@b.com" });
        Assert.IsType<BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Post_FacturaSubtotalCero_BadRequest()
    {
        var cli = new Cliente { Nombre = "C", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(cli);
        await _db.SaveChangesAsync();
        var c = new FacturasController(_db);
        var r = await c.Post(new Factura { ClienteId = cli.Id, Folio = "F-1", Subtotal = 0m });
        Assert.IsType<BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Post_FacturaClienteInexistente_BadRequest()
    {
        var c = new FacturasController(_db);
        var r = await c.Post(new Factura { ClienteId = 9999, Folio = "F-1", Subtotal = 100m });
        Assert.IsType<BadRequestObjectResult>(r.Result);
    }

    [Fact]
    public async Task Get_Clientes_Pagina2_Trae5De25()
    {
        for (int i = 1; i <= 25; i++)
            _db.Clientes.Add(new Cliente { Nombre = $"Cli {i:D2}", Rfc = $"AAA010101A{i:D2}", Email = $"c{i}@b.com" });
        await _db.SaveChangesAsync();
        var c = new ClientesController(_db);
        var p = PaginaDe(await c.Get(null, null, 2, 20));
        Assert.Equal(25, p.Total);
        Assert.Equal(2, p.Page);
        Assert.Equal(5, p.Items.Count);
    }

    [Fact]
    public async Task Get_Facturas_PaginaYTotalMonto()
    {
        var cli = new Cliente { Nombre = "C", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(cli);
        await _db.SaveChangesAsync();
        for (int i = 1; i <= 25; i++)
            _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = $"FX-{i:D2}", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = new DateTime(2026, 12, 1) });
        await _db.SaveChangesAsync();
        var c = new FacturasController(_db);
        var p = PaginaDe(await c.Get(null, null, null, null, null, null, null, null, null, null, 2, 20));
        Assert.Equal(25, p.Total);
        Assert.Equal(5, p.Items.Count);
        Assert.Equal(25 * 116m, p.TotalMonto);
    }

    [Fact]
    public async Task Get_EmpresaId_Filtra()
    {
        _db.Clientes.Add(new Cliente { Nombre = "E1", Rfc = "AAA010101AAA", Email = "a@b.com", EmpresaId = 1 });
        _db.Clientes.Add(new Cliente { Nombre = "E2", Rfc = "BBB010101BBB", Email = "b@b.com", EmpresaId = 2 });
        await _db.SaveChangesAsync();
        var c = new ClientesController(_db);
        var p = PaginaDe(await c.Get(null, 1, 1, 20));
        Assert.Equal(1, p.Total);
        Assert.Equal("E1", p.Items[0].Nombre);
    }
}
