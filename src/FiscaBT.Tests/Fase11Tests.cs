using FiscaBT.Api.Controllers;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Seguridad;
using FiscaBT.Api.Servicios;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;

namespace FiscaBT.Tests;

public class Fase11Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase11Tests()
    {
        _conn = new SqliteConnection("Data Source=:memory:");
        _conn.Open();
        var opts = new DbContextOptionsBuilder<FiscaDbContext>().UseSqlite(_conn).Options;
        _db = new FiscaDbContext(opts);
        _db.Database.EnsureCreated();
        _db.Usuarios.Add(new Usuario { Nombre = "Admin", Email = "admin@test.com", PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!x"), Rol = "Admin" });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }

    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:Key"] = "0123456789abcdef0123456789abcdef",
        ["Jwt:Issuer"] = "test",
        ["Jwt:Audience"] = "test"
    }).Build();

    private static AuthController Nuevo(AuthController c)
    {
        c.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        return c;
    }

    [Fact]
    public async Task Login_5Fallidos_Bloquea429()
    {
        var c = Nuevo(new AuthController(_db, Config(), new LoginRateLimiter()));
        for (var i = 0; i < 4; i++)
        {
            var r = await c.Login(new LoginDto("admin@test.com", "mal"));
            Assert.IsType<UnauthorizedObjectResult>(r);
        }
        var r5 = await c.Login(new LoginDto("admin@test.com", "mal"));
        var status = Assert.IsType<ObjectResult>(r5);
        Assert.Equal(429, status.StatusCode);
        Assert.True(await _db.Auditoria.AnyAsync(a => a.Accion == "LOGIN_FALLIDO"));
    }

    [Fact]
    public async Task Login_Ok_RegistraAuditoria()
    {
        var c = Nuevo(new AuthController(_db, Config(), new LoginRateLimiter()));
        var r = await c.Login(new LoginDto("admin@test.com", "Admin123!x"));
        Assert.IsType<OkObjectResult>(r);
        Assert.True(await _db.Auditoria.AnyAsync(a => a.Accion == "LOGIN"));
    }

    private static async Task<ActionExecutingContext> ContextoFiltro(string rol, string metodo)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = metodo;
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, rol) }, "test"));
        var ctx = new ActionExecutingContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()),
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            new object());
        var filtro = new SoloVerFiltro();
        var ejecutado = false;
        await filtro.OnActionExecutionAsync(ctx, () => { ejecutado = true; return Task.FromResult<ActionExecutedContext>(null!); });
        ctx.HttpContext.Items["ejecutado"] = ejecutado;
        return ctx;
    }

    [Fact]
    public async Task SoloVer_Post_Recibe403()
    {
        var ctx = await ContextoFiltro("Solo Ver", "POST");
        var obj = Assert.IsType<ObjectResult>(ctx.Result);
        Assert.Equal(403, obj.StatusCode);
        Assert.False((bool)ctx.HttpContext.Items["ejecutado"]!);
    }

    [Fact]
    public async Task SoloVer_Get_SiPasa()
    {
        var ctx = await ContextoFiltro("Solo Ver", "GET");
        Assert.Null(ctx.Result);
        Assert.True((bool)ctx.HttpContext.Items["ejecutado"]!);
    }

    [Fact]
    public async Task Admin_Post_SiPasa()
    {
        var ctx = await ContextoFiltro("Admin", "DELETE");
        Assert.Null(ctx.Result);
        Assert.True((bool)ctx.HttpContext.Items["ejecutado"]!);
    }
}
