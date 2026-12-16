using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class GastosTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly int _proveedorId;

    public GastosTests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        var p = new Proveedor { Nombre = "Proveedor Uno", Rfc = "XAXX010101000", Email = "p@test.com" };
        _db.Proveedores.Add(p);
        _db.SaveChanges();
        _proveedorId = p.Id;
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    [Fact]
    public async Task CrearGasto_SinProveedor_BadRequest()
    {
        var r = await new ProveedoresGastosController(_db).CrearGasto(new Gasto { ProveedorId = 0, Concepto = "Renta", Monto = 100m });
        Assert.IsType<BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task CrearGasto_Valido_ApareceEnLista()
    {
        var c = new ProveedoresGastosController(_db);
        var r = await c.CrearGasto(new Gasto { ProveedorId = _proveedorId, Concepto = "Prueba gasto", Monto = 1m, Categoria = "Servicios", MetodoPago = "Efectivo" });
        Assert.IsType<OkObjectResult>(r);
        var lista = await c.Gastos(null);
        var ok = Assert.IsType<OkObjectResult>(lista);
        var gastos = Assert.IsType<List<Gasto>>(ok.Value);
        Assert.Contains(gastos, g => g.Concepto == "Prueba gasto" && g.Monto == 1m);
    }
}
