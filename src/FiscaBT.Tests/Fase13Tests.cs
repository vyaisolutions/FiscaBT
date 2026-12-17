using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase13Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly int _facId;

    public Fase13Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        var cli = new Cliente { Nombre = "Cliente F13", Rfc = "F13X010101AAA", Email = "f13@test.com" };
        _db.Clientes.Add(cli);
        _db.SaveChanges();
        var f = new Factura { ClienteId = cli.Id, Folio = "F-130", Subtotal = 10000m, Total = 11600m, Fecha = new DateTime(2026, 12, 5) };
        _db.Facturas.Add(f);
        _db.SaveChanges();
        _facId = f.Id;
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    [Fact]
    public async Task Abono_MayorASaldo_Rechazado()
    {
        var c = new PagosNotasController(_db);
        var r = await c.RegistrarAbono(_facId, new AbonoDto(20000m, null, null));
        Assert.IsType<BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task Abonos_Parciales_LleganAPagada()
    {
        var c = new PagosNotasController(_db);
        await c.RegistrarAbono(_facId, new AbonoDto(6000m, new DateTime(2026, 12, 6), null));
        var media = await _db.Facturas.FindAsync(_facId);
        Assert.Equal("Parcial", media!.EstadoCobro);
        await c.RegistrarAbono(_facId, new AbonoDto(5600m, new DateTime(2026, 12, 7), null));
        var fin = await _db.Facturas.FindAsync(_facId);
        Assert.Equal("Pagada", fin!.EstadoCobro);
    }

    [Fact]
    public void CobradoPorMes_AgrupaBien()
    {
        var r = DashboardCobroService.CobradoPorMes(new[]
        {
            (new DateTime(2026, 12, 6), 6000m),
            (new DateTime(2026, 12, 7), 5600m),
            (new DateTime(2026, 11, 5), 100m)
        });
        Assert.Equal(11600m, r[(2026, 12)]);
        Assert.Equal(100m, r[(2026, 11)]);
    }
}
