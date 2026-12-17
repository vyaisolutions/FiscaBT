using FiscaBT.Api.Seguridad;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;

namespace FiscaBT.Tests;

public class SoloVerFiltroTests
{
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

    [Fact]
    public async Task SoloVer_NoPuedeBorrar()
    {
        var (paso, resultado) = await Ejecutar("DELETE", "/api/Facturas/1", "Solo Ver");
        Assert.False(paso);
        Assert.Equal(403, Assert.IsType<ObjectResult>(resultado).StatusCode);
    }

    [Fact]
    public async Task SoloVer_SiPuedeLogoutYPassword()
    {
        var (pasoLogout, _) = await Ejecutar("POST", "/api/Auth/logout", "Solo Ver");
        Assert.True(pasoLogout);
        var (pasoPwd, _) = await Ejecutar("POST", "/api/Auth/change-password", "Solo Ver");
        Assert.True(pasoPwd);
    }

    [Fact]
    public async Task SoloVer_SiPuedeLeer()
    {
        var (paso, _) = await Ejecutar("GET", "/api/Facturas", "Solo Ver");
        Assert.True(paso);
    }

    [Fact]
    public async Task Admin_PuedeBorrar()
    {
        var (paso, _) = await Ejecutar("DELETE", "/api/Facturas/1", "Admin");
        Assert.True(paso);
    }
}
