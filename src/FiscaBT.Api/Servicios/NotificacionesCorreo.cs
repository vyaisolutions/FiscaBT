using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Mail;

namespace FiscaBT.Api.Servicios;

public interface IEnviadorCorreo
{
    Task<bool> EnviarAsync(string para, string asunto, string cuerpo);
}

public class SmtpEnviador : IEnviadorCorreo
{
    private readonly IConfiguration _config;
    private readonly FiscaDbContext _db;

    public SmtpEnviador(IConfiguration config, FiscaDbContext db)
    {
        _config = config;
        _db = db;
    }

    public static async Task<string?> LeerAsync(FiscaDbContext db, IConfiguration config, string clave)
    {
        var nombreEnv = clave switch
        {
            "SmtpHost" => "SMTP_HOST",
            "SmtpPort" => "SMTP_PORT",
            "SmtpUser" => "SMTP_USER",
            "SmtpFrom" => "SMTP_FROM",
            "WhatsappNumero" => "WHATSAPP_NUMERO",
            _ => null
        };
        if (nombreEnv != null)
        {
            var env = config[nombreEnv];
            if (!string.IsNullOrWhiteSpace(env)) return env;
        }
        return (await db.ConfigValores.FirstOrDefaultAsync(c => c.Clave == clave))?.Valor;
    }

    public async Task<bool> EnviarAsync(string para, string asunto, string cuerpo)
    {
        try
        {
            var host = await LeerAsync(_db, _config, "SmtpHost");
            if (string.IsNullOrWhiteSpace(host)) return false;
            var portTxt = await LeerAsync(_db, _config, "SmtpPort");
            var puerto = int.TryParse(portTxt, out var p) ? p : 587;
            var user = await LeerAsync(_db, _config, "SmtpUser");
            var pass = _config["SMTP_PASSWORD"];
            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass)) return false;
            var from = await LeerAsync(_db, _config, "SmtpFrom") ?? user;
            using var cliente = new SmtpClient(host, puerto)
            {
                Credentials = new NetworkCredential(user, pass),
                EnableSsl = true
            };
            await cliente.SendMailAsync(new MailMessage(from, para, asunto, cuerpo));
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public static class RecordatorioService
{
    public static async Task<int> EnviarPendientesAsync(FiscaDbContext db, IEnviadorCorreo correo,
        DateTime hoy, Func<string, string, Task> auditar)
    {
        var objetivo = hoy.Date.AddDays(3);
        var fin = objetivo.AddDays(1);
        var facturas = await db.Facturas.Include(f => f.Cliente)
            .Where(f => (f.EstadoCobro == "Pendiente" || f.EstadoCobro == "Parcial")
                && f.FechaVencimiento != null
                && f.FechaVencimiento >= objetivo && f.FechaVencimiento < fin)
            .ToListAsync();
        int enviados = 0;
        foreach (var f in facturas)
        {
            if (await db.RecordatoriosEnviados.AnyAsync(r => r.FacturaId == f.Id && r.Fecha == hoy.Date))
                continue;
            var cuerpo = $"Hola {f.Cliente?.Nombre}, tu factura {f.Folio} por ${f.Total} vence {f.FechaVencimiento:yyyy-MM-dd}. Me confirmas pago? - FiscaBT";
            bool ok = false;
            if (!string.IsNullOrWhiteSpace(f.Cliente?.Email))
                ok = await correo.EnviarAsync(f.Cliente.Email, $"Factura {f.Folio} vence en 3 dias", cuerpo);
            var canal = ok ? "Correo" : "App";
            db.RecordatoriosEnviados.Add(new RecordatorioEnviado { FacturaId = f.Id, Canal = canal, Fecha = hoy.Date });
            db.Notificaciones.Add(new Notificacion { Tipo = canal, Mensaje = cuerpo, Fecha = DateTime.UtcNow });
            await auditar("RECORDATORIO_ENVIADO", $"{canal} factura {f.Folio} a {f.Cliente?.Email}");
            enviados++;
        }
        await db.SaveChangesAsync();
        return enviados;
    }
}

public class RecordatoriosDiariosService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RecordatoriosDiariosService> _log;

    public RecordatoriosDiariosService(IServiceScopeFactory scopes, ILogger<RecordatoriosDiariosService> log)
    {
        _scopes = scopes;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var ahora = DateTime.Now;
            var proximo = ahora.Hour < 8 ? ahora.Date.AddHours(8) : ahora.Date.AddDays(1).AddHours(8);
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
                var correo = scope.ServiceProvider.GetRequiredService<IEnviadorCorreo>();
                if (!db.Database.IsSqlite()) continue;
                await RecordatorioService.EnviarPendientesAsync(db, correo, DateTime.Today,
                    (accion, detalle) =>
                    {
                        db.Auditoria.Add(new Auditoria { Quien = "sistema", Accion = accion, Detalle = detalle });
                        return Task.CompletedTask;
                    });
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Recordatorios diarios fallo");
            }
        }
    }
}
