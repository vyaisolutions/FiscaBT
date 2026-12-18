using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace FiscaBT.Tests;

public class Fase30Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase30Tests()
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
    public void AdminController_ExigeRolAdmin()
    {
        var attr = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal("Admin", attr!.Roles);
    }

    [Fact]
    public void AlertasController_ExigeRolAdmin()
    {
        var attr = typeof(AlertasController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal("Admin", attr!.Roles);
    }

    [Fact]
    public void AyudaHtml_Existe()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var ayuda = Path.Combine(dir.FullName, "src", "FiscaBT.Api", "wwwroot", "ayuda.html");
            if (File.Exists(ayuda))
            {
                var html = File.ReadAllText(ayuda);
                Assert.Contains("buscar", html.ToLowerInvariant());
                return;
            }
            dir = dir.Parent!;
        }
        Assert.Fail("No se encontro wwwroot/ayuda.html");
    }

    [Fact]
    public async Task Estado_TraeVersionClientesYCommit()
    {
        var a = new AdminController(_db);
        var r = await a.Estado();
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(r);
        var txt = ok.Value!.ToString()!;
        Assert.Contains("version", txt.ToLowerInvariant());
        Assert.Contains("commit", txt.ToLowerInvariant());
        Assert.Contains("clientes", txt.ToLowerInvariant());
    }
}
