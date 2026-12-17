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

public class Fase24Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;

    public Fase24Tests()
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

    private static async Task<(bool paso, object? resultado)> Ejecutar(string metodo, string ruta, string rol)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = metodo;
        http.Request.Path = ruta;
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, rol) }, "test"));
        var actCtx = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var execCtx = new ActionExecutingContext(actCtx, new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
        bool paso = false;
        await new SoloVerFiltro().OnActionExecutionAsync(execCtx, () =>
        {
            paso = true;
            return Task.FromResult(new ActionExecutedContext(actCtx, new List<IFilterMetadata>(), new object()));
        });
        return (paso, execCtx.Result);
    }

    [Theory]
    [InlineData("GET", "/api/Admin/configuracion")]
    [InlineData("GET", "/api/Admin/respaldos")]
    [InlineData("GET", "/api/Admin/estado")]
    [InlineData("DELETE", "/api/Facturas/5")]
    [InlineData("PUT", "/api/Facturas/5")]
    [InlineData("POST", "/api/Contabilidad/cerrar-mes")]
    [InlineData("POST", "/api/ResumenIA/generar")]
    [InlineData("POST", "/api/Exportaciones/facturas-excel")]
    public async Task Cobranza_Bloqueado(string metodo, string ruta)
    {
        var (paso, resultado) = await Ejecutar(metodo, ruta, "Cobranza");
        Assert.False(paso);
        Assert.Equal(403, Assert.IsType<ObjectResult>(resultado).StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/Facturas/5/abonos")]
    [InlineData("POST", "/api/Facturas/5/marcar-pagada")]
    [InlineData("POST", "/api/Facturas/5/link-cobro")]
    [InlineData("POST", "/api/Admin/enviar-recordatorios")]
    [InlineData("GET", "/api/Facturas")]
    [InlineData("GET", "/api/Contabilidad/resumen")]
    public async Task Cobranza_Permitido(string metodo, string ruta)
    {
        var (paso, _) = await Ejecutar(metodo, ruta, "Cobranza");
        Assert.True(paso);
    }

    [Fact]
    public async Task Desactivar_MataSesion()
    {
        _db.Usuarios.Add(new Usuario { Nombre = "Cob", Email = "cob@t.com", PasswordHash = "x", Rol = "Cobranza", SesionVersion = 1 });
        await _db.SaveChangesAsync();
        var u = await _db.Usuarios.SingleAsync(x => x.Email == "cob@t.com");
        var c = new AdminController(_db);
        c.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        var r = await c.DesactivarUsuario(u.Id);
        Assert.IsType<OkObjectResult>(r);
        var despues = await _db.Usuarios.FindAsync(u.Id);
        Assert.False(despues!.Activo);
        Assert.Equal(2, despues.SesionVersion);
    }

    [Fact]
    public async Task Desactivar_Admin_Rechaza()
    {
        _db.Usuarios.Add(new Usuario { Nombre = "Adm", Email = "adm@t.com", PasswordHash = "x", Rol = "Admin" });
        await _db.SaveChangesAsync();
        var u = await _db.Usuarios.SingleAsync(x => x.Email == "adm@t.com");
        var c = new AdminController(_db);
        c.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        Assert.IsType<BadRequestObjectResult>(await c.DesactivarUsuario(u.Id));
    }

    [Fact]
    public async Task Login_Desactivado_401()
    {
        _db.Usuarios.Add(new Usuario { Nombre = "Off", Email = "off@t.com", PasswordHash = BCrypt.Net.BCrypt.HashPassword("Xy123456"), Rol = "Cobranza", Activo = false });
        await _db.SaveChangesAsync();
        var auth = new AuthController(_db, new ConfigurationBuilder().Build(), new LoginRateLimiter());
        auth.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        Assert.IsType<UnauthorizedObjectResult>(await auth.Login(new LoginDto("off@t.com", "Xy123456")));
    }
}
