using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase23Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase23Tests()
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
    public async Task MesVacio_NoRompe()
    {
        var txt = await ResumenIAService.GenerarAsync(_db, 2026, 12);
        Assert.Contains("Sin facturas", txt);
        Assert.Contains("Recomendacion", txt);
    }

    [Fact]
    public async Task Resumen_ConDatosYComparativa()
    {
        var a = new Cliente { Nombre = "Top23", Rfc = "AAA010101AAA", Email = "a@b.com" };
        var b = new Cliente { Nombre = "Otro23", Rfc = "BBB010101BBB", Email = "b@b.com" };
        _db.Clientes.AddRange(a, b);
        await _db.SaveChangesAsync();
        _db.Facturas.Add(new Factura { ClienteId = a.Id, Folio = "F-231", Subtotal = 1000m, Iva = 160m, Total = 1160m, Fecha = new DateTime(2026, 12, 3), EstadoCobro = "Pagada" });
        _db.Facturas.Add(new Factura { ClienteId = b.Id, Folio = "F-232", Subtotal = 5000m, Iva = 800m, Total = 5800m, Fecha = new DateTime(2026, 12, 10), EstadoCobro = "Pendiente", FechaVencimiento = new DateTime(2026, 11, 1) });
        _db.Facturas.Add(new Factura { ClienteId = b.Id, Folio = "F-233", Subtotal = 1000m, Iva = 160m, Total = 1160m, Fecha = new DateTime(2026, 11, 5), EstadoCobro = "Pagada" });
        var prov = new Proveedor { Nombre = "Prov23", Rfc = "XAXX010101000", Email = "p@t.com" };
        _db.Proveedores.Add(prov);
        await _db.SaveChangesAsync();
        _db.Gastos.Add(new Gasto { ProveedorId = prov.Id, Concepto = "Gas", Monto = 1000m, Categoria = "Gasolina", MetodoPago = "Efectivo", Estado = "Pagado", Fecha = new DateTime(2026, 12, 7) });
        _db.Gastos.Add(new Gasto { ProveedorId = prov.Id, Concepto = "Gas", Monto = 100m, Categoria = "Gasolina", MetodoPago = "Efectivo", Estado = "Pagado", Fecha = new DateTime(2026, 11, 7) });
        await _db.SaveChangesAsync();
        var txt = await ResumenIAService.GenerarAsync(_db, 2026, 12);
        Assert.Contains("Otro23", txt);
        Assert.Contains("Cobrado", txt);
        Assert.Contains("subio", txt);
        Assert.Contains("gasolina", txt);
        Assert.Contains("vencidas", txt);
    }

    [Fact]
    public async Task Comparativa_SinMesAnterior_NoDividePorCero()
    {
        var c = new Cliente { Nombre = "C23", Rfc = "AAA010101AAA", Email = "a@b.com" };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        _db.Facturas.Add(new Factura { ClienteId = c.Id, Folio = "F-234", Subtotal = 100m, Iva = 16m, Total = 116m, Fecha = new DateTime(2026, 12, 1), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var txt = await ResumenIAService.GenerarAsync(_db, 2026, 12);
        Assert.Contains("sin datos del mes anterior", txt);
    }
}
