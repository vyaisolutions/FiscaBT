using FiscaBT.Api.Servicios;

namespace FiscaBT.Tests;

public class AntifraudeTests
{
    private static readonly DateTime Ahora = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
    private static DatosEvaluacion Base() => new(1000m, Ahora.AddDays(-30), Ahora, 1, false);

    [Fact]
    public void Regla_MontoAlto_Suma40()
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = 50001m });
        Assert.Equal(40, r.Score);
        Assert.Contains("Monto alto", r.Reglas);
    }

    [Fact]
    public void Regla_MontoAlto_NoAplicaEn50000()
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = 50000m });
        Assert.DoesNotContain("Monto alto", r.Reglas);
    }

    [Fact]
    public void Regla_ClienteNuevo_Suma20()
    {
        var r = AntifraudeService.Evaluar(Base() with { ClienteCreadoEn = Ahora.AddDays(-3) });
        Assert.Equal(20, r.Score);
        Assert.Contains("Cliente nuevo", r.Reglas);
    }

    [Fact]
    public void Regla_ClienteNuevo_NoAplicaCon7DiasOMas()
    {
        var r = AntifraudeService.Evaluar(Base() with { ClienteCreadoEn = Ahora.AddDays(-7) });
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Regla_Velocidad_Suma30()
    {
        var r = AntifraudeService.Evaluar(Base() with { FacturasUltimaHora = 4 });
        Assert.Equal(30, r.Score);
        Assert.Contains("Velocidad", r.Reglas);
    }

    [Fact]
    public void Regla_Velocidad_NoAplicaCon3()
    {
        var r = AntifraudeService.Evaluar(Base() with { FacturasUltimaHora = 3 });
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Regla_FolioDuplicado_Suma50YBloquea()
    {
        var r = AntifraudeService.Evaluar(Base() with { FolioDuplicado = true });
        Assert.Equal(50, r.Score);
        Assert.Contains("Folio duplicado", r.Reglas);
        Assert.True(r.Bloqueada);
        Assert.Equal("RECHAZADA", r.Decision);
    }

    [Theory]
    [InlineData(10000)]
    [InlineData(50000)]
    public void Regla_MontoRedondo_Suma10(decimal total)
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = total });
        Assert.Contains("Monto redondo sospechoso", r.Reglas);
        Assert.Equal(10, r.Score);
    }

    [Fact]
    public void Regla_MontoRedondo_100000_TambienEsMontoAlto()
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = 100000m });
        Assert.Contains("Monto redondo sospechoso", r.Reglas);
        Assert.Contains("Monto alto", r.Reglas);
        Assert.Equal(50, r.Score);
    }

    [Fact]
    public void Umbral_Rechazada_Desde70()
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = 60000m, FacturasUltimaHora = 4 });
        Assert.Equal(70, r.Score);
        Assert.Equal("RECHAZADA", r.Decision);
    }

    [Fact]
    public void Umbral_Revision_Entre40Y69()
    {
        var r = AntifraudeService.Evaluar(Base() with { Total = 60000m });
        Assert.Equal(40, r.Score);
        Assert.Equal("REVISION", r.Decision);
        var r2 = AntifraudeService.Evaluar(Base() with { Total = 60000m, ClienteCreadoEn = Ahora.AddDays(-1) });
        Assert.Equal(60, r2.Score);
        Assert.Equal("REVISION", r2.Decision);
    }

    [Fact]
    public void Umbral_Aprobada_Menor40()
    {
        var r = AntifraudeService.Evaluar(Base());
        Assert.Equal(0, r.Score);
        Assert.Equal("APROBADA", r.Decision);
        var r2 = AntifraudeService.Evaluar(Base() with { FacturasUltimaHora = 4 });
        Assert.Equal(30, r2.Score);
        Assert.Equal("APROBADA", r2.Decision);
    }
}
