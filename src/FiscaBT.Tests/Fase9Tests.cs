using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class Fase9Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase9Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        var cli = new Cliente { Nombre = "Donaldo gonzales", Rfc = "GODL260101AAA", Email = "d@test.com" };
        var otro = new Cliente { Nombre = "Otro Cliente", Rfc = "OTRO260101BBB", Email = "o@test.com" };
        _db.Clientes.AddRange(cli, otro);
        _db.SaveChangesAsync().Wait();
        var hoy = DateTime.UtcNow.Date;
        _db.Facturas.AddRange(
            new Factura { ClienteId = cli.Id, Folio = "F-004", FolioFiscal = "FF-004", Descripcion = "Servicios", Notas = "Nota uno", Subtotal = 1000m, Total = 1160m, Fecha = new DateTime(2026, 12, 5), FechaVencimiento = hoy.AddDays(-2), EstadoCobro = "Pendiente" },
            new Factura { ClienteId = cli.Id, Folio = "F-005", FolioFiscal = "FF-005", Descripcion = "Venta", Notas = "Nota dos", Subtotal = 1000m, Total = 1160m, Fecha = new DateTime(2026, 12, 6), FechaVencimiento = hoy.AddDays(2), EstadoCobro = "Pendiente" },
            new Factura { ClienteId = otro.Id, Folio = "F-006", FolioFiscal = "FF-006", Descripcion = "Otro", Notas = "", Subtotal = 500m, Total = 580m, Fecha = new DateTime(2026, 11, 6), FechaVencimiento = new DateTime(2026, 11, 20), EstadoCobro = "Pagada" });
        _db.SaveChangesAsync().Wait();
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    private static List<Factura> Valor(ActionResult<List<Factura>> r)
    {
        if (r.Value != null) return Assert.IsType<List<Factura>>(r.Value);
        return Assert.IsType<List<Factura>>(Assert.IsType<OkObjectResult>(r.Result).Value);
    }

    [Fact]
    public async Task FiltroTexto_EncuentraPorFolioYPorCliente()
    {
        var c = new FacturasController(_db);
        Assert.Single(Valor(await c.Get("F-004", null, null, null, null, null, null, null, null)));
        Assert.Equal(2, Valor(await c.Get("Donaldo", null, null, null, null, null, null, null, null)).Count);
        Assert.Single(Valor(await c.Get("FF-005", null, null, null, null, null, null, null, null)));
    }

    [Fact]
    public async Task FiltroEstadoYMes_Combinados()
    {
        var c = new FacturasController(_db);
        var r = Valor(await c.Get(null, null, null, null, null, null, null, "Pendiente", "2026-12"));
        Assert.Equal(2, r.Count);
        var v = Valor(await c.Get(null, null, null, null, null, null, null, "VENCIDA", null));
        Assert.Single(v);
        Assert.Equal("F-004", v[0].Folio);
        Assert.Empty(Valor(await c.Get(null, null, null, null, null, null, null, "VENCIDA", "2026-11")));
    }

    [Fact]
    public async Task LimpiarFiltros_RegresaTodo()
    {
        var c = new FacturasController(_db);
        Assert.Equal(3, Valor(await c.Get(null, null, null, null, null, null, null, null, null)).Count);
    }

    [Fact]
    public async Task Urgente_Borde3DiasVs4Dias()
    {
        var hoy = DateTime.UtcNow.Date;
        var cli = await _db.Clientes.FirstAsync();
        _db.Facturas.AddRange(
            new Factura { ClienteId = cli.Id, Folio = "F-100", Subtotal = 10m, Total = 11.6m, Fecha = hoy, FechaVencimiento = hoy.AddDays(3), EstadoCobro = "Pendiente" },
            new Factura { ClienteId = cli.Id, Folio = "F-101", Subtotal = 10m, Total = 11.6m, Fecha = hoy, FechaVencimiento = hoy.AddDays(4), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var r = await new ReportesController(_db).PorCobrarUrgente();
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("Vencidas").GetInt32());
        Assert.Equal(2, root.GetProperty("PorVencer3Dias").GetInt32());
        var marcas = root.GetProperty("Items").EnumerateArray().Select(i => i.GetProperty("Marca").GetString()).ToList();
        Assert.DoesNotContain("AL_CORRIENTE", marcas.Take(3).ToList());
        Assert.Contains("POR_VENCER", marcas);
    }

    [Fact]
    public async Task Urgente_SoloTop5Ordenado()
    {
        var hoy = DateTime.UtcNow.Date;
        var cli = await _db.Clientes.FirstAsync();
        for (var i = 0; i < 6; i++)
            _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = $"F-T{i}", Subtotal = 10m, Total = 11.6m, Fecha = hoy, FechaVencimiento = hoy.AddDays(-10 - i), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var r = await new ReportesController(_db).PorCobrarUrgente();
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var items = doc.RootElement.GetProperty("Items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        var dias = items.Select(i => i.GetProperty("DiasRestantes").GetInt32()).ToList();
        Assert.Equal(dias.OrderBy(d => d).ToList(), dias);
    }

    [Fact]
    public async Task Urgente_OrdenaYMarca()
    {
        var r = await new ReportesController(_db).PorCobrarUrgente();
        var ok = Assert.IsType<OkObjectResult>(r);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("Vencidas").GetInt32());
        Assert.Equal(1, root.GetProperty("PorVencer3Dias").GetInt32());
        var items = root.GetProperty("Items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("VENCIDA", items[0].GetProperty("Marca").GetString());
        Assert.Equal("POR_VENCER", items[1].GetProperty("Marca").GetString());
        Assert.Equal(2, items[1].GetProperty("DiasRestantes").GetInt32());
    }
}
