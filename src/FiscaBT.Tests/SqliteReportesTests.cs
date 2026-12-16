using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class SqliteReportesTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public SqliteReportesTests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        var cliente = new Cliente { Nombre = "Cliente Uno", Rfc = "XAXX010101000", Email = "uno@test.com", CreadoEn = new DateTime(2026, 12, 2) };
        _db.Clientes.Add(cliente);
        _db.SaveChanges();
        var proveedor = new Proveedor { Nombre = "Proveedor Uno", Rfc = "XAXX010101000", Email = "p@test.com" };
        _db.Proveedores.Add(proveedor);
        _db.SaveChanges();
        _db.Facturas.Add(new Factura { ClienteId = cliente.Id, Folio = "F-1", Subtotal = 1000m, Iva = 160m, Total = 1160m, Fecha = new DateTime(2026, 12, 10) });
        _db.Gastos.Add(new Gasto { Fecha = new DateTime(2026, 12, 11), ProveedorId = proveedor.Id, Concepto = "Renta", Monto = 200m, Estado = "Pendiente" });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    [Fact]
    public async Task Resumen_NoFallaEnSqlite()
    {
        var r = await new ReportesController(_db).Resumen();
        Assert.IsType<OkObjectResult>(r);
    }

    [Fact]
    public async Task Mensual_NoFallaEnSqlite()
    {
        var r = await new ReportesController(_db).Mensual(2026, 12);
        Assert.IsType<OkObjectResult>(r);
    }

    [Fact]
    public async Task GastosResumen_NoFallaEnSqlite()
    {
        var r = await new ReportesController(_db).GastosResumen();
        Assert.IsType<OkObjectResult>(r);
    }

    [Fact]
    public async Task TotalPorClienteYMes_NoFallanEnSqlite()
    {
        var c = await new ReportesController(_db).TotalPorCliente();
        var m = await new ReportesController(_db).TotalPorMes(2026);
        Assert.IsType<OkObjectResult>(c);
        Assert.IsType<OkObjectResult>(m);
    }
}
