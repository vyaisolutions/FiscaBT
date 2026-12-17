using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FiscaBT.Api.Seguridad;

public class SoloVerFiltro : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var metodo = context.HttpContext.Request.Method;
        var soloLectura = HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo);
        var ruta = context.HttpContext.Request.Path.Value ?? "";
        var esAuthPropia = ruta.StartsWith("/api/Auth/login", StringComparison.OrdinalIgnoreCase)
            || ruta.StartsWith("/api/Auth/logout", StringComparison.OrdinalIgnoreCase)
            || ruta.StartsWith("/api/Auth/change-password", StringComparison.OrdinalIgnoreCase);
        if (!soloLectura && !esAuthPropia && context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Solo Ver")
        {
            context.Result = new ObjectResult("Solo lectura") { StatusCode = 403 };
            return;
        }
        await next();
    }
}
