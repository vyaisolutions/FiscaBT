using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Tests;

public class EmpresaTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public EmpresaTests()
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

    private static Empresa Valida() => new()
    {
        Nombre = "VyAISolutions",
        Rfc = "XAXX010101000",
        Direccion = "Calle 1, CDMX",
        Telefono = "5512345678",
        Email = "hola@vyai.mx",
        Logo = ""
    };

    [Fact]
    public async Task GuardarEmpresa_RfcCorto_BadRequest()
    {
        var datos = Valida();
        datos.Rfc = "CORTO";
        var r = await new AdminController(_db).GuardarEmpresa(datos);
        Assert.IsType<BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task GuardarEmpresa_TelefonoMalo_BadRequest()
    {
        var datos = Valida();
        datos.Telefono = "123";
        var r = await new AdminController(_db).GuardarEmpresa(datos);
        Assert.IsType<BadRequestObjectResult>(r);
    }

    [Fact]
    public async Task GuardarEmpresa_Valida_PersisteAlReleer()
    {
        var c = new AdminController(_db);
        var r = await c.GuardarEmpresa(Valida());
        Assert.IsType<OkObjectResult>(r);
        var leida = await c.Empresa();
        var ok = Assert.IsType<OkObjectResult>(leida);
        var e = Assert.IsType<Empresa>(ok.Value);
        Assert.Equal("VyAISolutions", e.Nombre);
        Assert.Equal("XAXX010101000", e.Rfc);
    }
}
