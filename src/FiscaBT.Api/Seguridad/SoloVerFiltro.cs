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
        var rol = context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

        if (rol == "Solo Ver" && !soloLectura && !esAuthPropia)
        {
            context.Result = new ObjectResult("Solo lectura") { StatusCode = 403 };
            return;
        }

        if (rol == "Cobranza" && !esAuthPropia)
        {
            if (soloLectura)
            {
                var verBloqueado = ruta.StartsWith("/api/Admin/configuracion", StringComparison.OrdinalIgnoreCase)
                    || ruta.StartsWith("/api/Admin/respaldos", StringComparison.OrdinalIgnoreCase)
                    || ruta.StartsWith("/api/Admin/estado", StringComparison.OrdinalIgnoreCase);
                if (verBloqueado)
                {
                    context.Result = new ObjectResult("Rol Cobranza sin permiso") { StatusCode = 403 };
                    return;
                }
            }
            else
            {
                var pagoOk = ruta.StartsWith("/api/Facturas/", StringComparison.OrdinalIgnoreCase)
                    && (ruta.EndsWith("/abonos", StringComparison.OrdinalIgnoreCase)
                        || ruta.EndsWith("/marcar-pagada", StringComparison.OrdinalIgnoreCase)
                        || ruta.EndsWith("/link-cobro", StringComparison.OrdinalIgnoreCase));
                var recordatorioOk = ruta.Equals("/api/Admin/enviar-recordatorios", StringComparison.OrdinalIgnoreCase);
                if (!pagoOk && !recordatorioOk)
                {
                    context.Result = new ObjectResult("Rol Cobranza sin permiso") { StatusCode = 403 };
                    return;
                }
            }
        }

        await next();
    }
}
