using FiscaBT.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Api.Servicios;

public class RespaldoNocturnoService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;
    private readonly ILogger<RespaldoNocturnoService> _log;

    public RespaldoNocturnoService(IServiceScopeFactory scopes, IWebHostEnvironment env,
        IConfiguration config, ILogger<RespaldoNocturnoService> log)
    {
        _scopes = scopes;
        _env = env;
        _config = config;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var ahora = DateTime.Now;
            var proximo = ahora.Hour < 2 ? ahora.Date.AddHours(2) : ahora.Date.AddDays(1).AddHours(2);
            try
            {
                await Task.Delay(proximo - ahora, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<FiscaDbContext>();
                if (!db.Database.IsSqlite()) continue;
                var cs = db.Database.GetConnectionString()!;
                await RespaldoService.CrearRespaldoAsync(cs, RespaldoService.Carpeta(_env.ContentRootPath));
                _log.LogInformation("Respaldo nocturno generado");
                var (alertas, _, _) = await AlertasService.GenerarAsync(db, DateTime.Today);
                if (alertas.Count > 0)
                {
                    db.Notificaciones.Add(new FiscaBT.Api.Models.Notificacion
                    {
                        Tipo = "ALERTAS_NOCTURNAS",
                        Mensaje = $"{alertas.Count} alertas generadas en revision nocturna",
                        Fecha = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                    _log.LogInformation("Alertas nocturnas: {N}", alertas.Count);
                }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Respaldo nocturno fallo");
            }
        }
    }
}
