using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase29Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase29Tests()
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

    [Fact]
    public async Task SinDatos_NoRompeYVacio()
    {
        var (alertas, deudores, gastos) = await AlertasService.GenerarAsync(_db, DateTime.Today);
        Assert.Empty(alertas);
        Assert.Empty(deudores);
        Assert.Empty(gastos);
    }

    private async Task SembrarAsync()
    {
        var prov = new Proveedor { Nombre = "Prov29", Rfc = "PRV290101AA1", Email = "p@t.mx", Telefono = "8111111111" };
        _db.Proveedores.Add(prov);
        var c1 = new Cliente { Nombre = "Deudor29", Rfc = "DEU290101AA1", Email = "d@t.mx" };
        var c2 = new Cliente { Nombre = "Vencido29", Rfc = "VEN290101AA1", Email = "v@t.mx" };
        _db.Clientes.AddRange(c1, c2);
        await _db.SaveChangesAsync();
        var hoy = DateTime.Today;
        _db.Facturas.Add(new Factura { ClienteId = c1.Id, Folio = "A29-1", Subtotal = 20000m, Iva = 3200m, Total = 23200m, Fecha = hoy.AddDays(-20) });
        _db.Facturas.Add(new Factura { ClienteId = c2.Id, Folio = "A29-2", Subtotal = 1000m, Iva = 160m, Total = 1160m, Fecha = hoy.AddDays(-40), FechaVencimiento = hoy.AddDays(-40) });
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        _db.Gastos.Add(new Gasto { ProveedorId = prov.Id, Concepto = "Renta ant", Monto = 1000m, Categoria = "Renta", Fecha = inicioMes.AddMonths(-1).AddDays(5) });
        _db.Gastos.Add(new Gasto { ProveedorId = prov.Id, Concepto = "Renta act", Monto = 2000m, Categoria = "Renta", Fecha = hoy });
        _db.Gastos.Add(new Gasto { ProveedorId = prov.Id, Concepto = "Luz", Monto = 100m, Categoria = "Luz", Fecha = hoy });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task GeneraLas4AlertasYTopOrdenado()
    {
        await SembrarAsync();
        var (alertas, deudores, gastos) = await AlertasService.GenerarAsync(_db, DateTime.Today);
        var tipos = alertas.Select(a => a.Tipo).ToList();
        Assert.Contains("VENCIDA_30", tipos);
        Assert.Contains("DEUDOR_ALTO", tipos);
        Assert.Contains("GASTO_ALTO", tipos);
        Assert.Contains("SIN_ABONO", tipos);
        Assert.Equal("Deudor29", deudores[0].Nombre);
        Assert.True(deudores.SequenceEqual(deudores.OrderByDescending(d => d.Total)));
        Assert.Equal("Renta", gastos[0].Nombre);
        Assert.True(gastos.Count <= 5 && deudores.Count <= 5);
    }

    [Fact]
    public async Task Controller_ListaYPdf()
    {
        await SembrarAsync();
        var c = new AlertasController(_db);
        var r = await c.Listar();
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(r);
        Assert.Contains("4", ok.Value!.ToString());
        var pdf = await c.ExportarPdf();
        var file = Assert.IsType<Microsoft.AspNetCore.Mvc.FileContentResult>(pdf);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.True(file.FileContents.Length > 100);
    }
}
