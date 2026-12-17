using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FiscaBT.Tests;

public class Fase17Tests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly FiscaDbContext _db;
    private readonly IConfiguration _cfg = new ConfigurationBuilder().Build();

    private class FakeCorreo : IEnviadorCorreo
    {
        public readonly List<string> Para = new();
        public bool Ok = true;
        public Task<bool> EnviarAsync(string para, string asunto, string cuerpo)
        {
            if (Ok) Para.Add(para);
            return Task.FromResult(Ok);
        }
    }

    public Fase17Tests()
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

    private async Task<Cliente> NuevoClienteAsync(string email)
    {
        var c = new Cliente { Nombre = "Cli17", Rfc = "AAA010101AAA", Email = email };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    private static Task AuditarNada(string a, string d) => Task.CompletedTask;

    [Fact]
    public async Task EnviaSoloVenceEn3DiasYPendiente()
    {
        var cli = await NuevoClienteAsync("cli17@test.com");
        var hoy = DateTime.Today;
        _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = "F-171", Subtotal = 100m, Total = 116m, Fecha = hoy, FechaVencimiento = hoy.AddDays(3), EstadoCobro = "Pendiente" });
        _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = "F-172", Subtotal = 100m, Total = 116m, Fecha = hoy, FechaVencimiento = hoy.AddDays(3), EstadoCobro = "Pagada" });
        _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = "F-173", Subtotal = 100m, Total = 116m, Fecha = hoy, FechaVencimiento = hoy.AddDays(5), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var fake = new FakeCorreo();
        var n = await RecordatorioService.EnviarPendientesAsync(_db, fake, hoy, AuditarNada);
        Assert.Equal(1, n);
        Assert.Single(fake.Para);
        Assert.Equal("cli17@test.com", fake.Para[0]);
        Assert.Equal("Correo", (await _db.RecordatoriosEnviados.SingleAsync()).Canal);
    }

    [Fact]
    public async Task NoEnviaDuplicadoMismoDia()
    {
        var cli = await NuevoClienteAsync("cli17b@test.com");
        var hoy = DateTime.Today;
        _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = "F-174", Subtotal = 100m, Total = 116m, Fecha = hoy, FechaVencimiento = hoy.AddDays(3), EstadoCobro = "Parcial" });
        await _db.SaveChangesAsync();
        var fake = new FakeCorreo();
        Assert.Equal(1, await RecordatorioService.EnviarPendientesAsync(_db, fake, hoy, AuditarNada));
        Assert.Equal(0, await RecordatorioService.EnviarPendientesAsync(_db, fake, hoy, AuditarNada));
        Assert.Single(fake.Para);
    }

    [Fact]
    public async Task SinSmtp_RegistraCanalApp()
    {
        var cli = await NuevoClienteAsync("cli17c@test.com");
        var hoy = DateTime.Today;
        _db.Facturas.Add(new Factura { ClienteId = cli.Id, Folio = "F-175", Subtotal = 100m, Total = 116m, Fecha = hoy, FechaVencimiento = hoy.AddDays(3), EstadoCobro = "Pendiente" });
        await _db.SaveChangesAsync();
        var fake = new FakeCorreo { Ok = false };
        Assert.Equal(1, await RecordatorioService.EnviarPendientesAsync(_db, fake, hoy, AuditarNada));
        Assert.Equal("App", (await _db.RecordatoriosEnviados.SingleAsync()).Canal);
        Assert.Equal("App", (await _db.Notificaciones.SingleAsync()).Tipo);
    }
}
