using FiscaBT.Api.Servicios;

namespace FiscaBT.Tests;

public class DashboardTests
{
    private static readonly List<FacturaDashboard> Facturas = new()
    {
        new(1, "Cliente A", 1160m, new DateTime(2026, 12, 10)),
        new(2, "Cliente B", 2000m, new DateTime(2026, 12, 11)),
        new(3, "Cliente A", 1000m, new DateTime(2026, 11, 5)),
        new(4, "Cliente C", 500m, new DateTime(2026, 12, 12))
    };
    private static readonly List<ComisionDashboard> Comisiones = new()
    {
        new(1, 40.60m, 1112.90m),
        new(2, 70.00m, 1918.80m),
        new(3, 35.00m, 959.40m)
    };
    private static readonly List<AntifraudeDashboard> Antifraude = new()
    {
        new(1, "APROBADA"),
        new(2, "RECHAZADA"),
        new(4, "RECHAZADA"),
        new(3, "REVISION")
    };

    [Fact]
    public void Totales_SinFiltro()
    {
        var d = DashboardService.Calcular(Facturas, Comisiones, Antifraude);
        Assert.Equal(4660m, d.TotalFacturado);
        Assert.Equal(145.60m, d.TotalComisiones);
        Assert.Equal(3991.10m, d.TotalNeto);
        Assert.Equal(2, d.TotalAntifraudeRechazadas);
    }

    [Fact]
    public void FiltroPorMes_SoloDiciembre()
    {
        var d = DashboardService.Calcular(Facturas, Comisiones, Antifraude, 2026, 12);
        Assert.Equal(3660m, d.TotalFacturado);
        Assert.Equal(110.60m, d.TotalComisiones);
        Assert.Equal(3031.70m, d.TotalNeto);
        Assert.Equal(2, d.TotalAntifraudeRechazadas);
    }

    [Fact]
    public void FiltroPorMes_MesSinDatos()
    {
        var d = DashboardService.Calcular(Facturas, Comisiones, Antifraude, 2026, 1);
        Assert.Equal(0m, d.TotalFacturado);
        Assert.Equal(0m, d.TotalComisiones);
        Assert.Equal(0, d.TotalAntifraudeRechazadas);
        Assert.Empty(d.TopClientes);
    }

    [Fact]
    public void Top5_OrdenadoPorFacturado()
    {
        var d = DashboardService.Calcular(Facturas, Comisiones, Antifraude);
        Assert.Equal("Cliente A", d.TopClientes[0].Cliente);
        Assert.Equal(2160m, d.TopClientes[0].TotalFacturado);
        Assert.Equal("Cliente B", d.TopClientes[1].Cliente);
        Assert.True(d.TopClientes.Count <= 5);
    }

    [Fact]
    public void Top5_RespetaFiltroPorMes()
    {
        var d = DashboardService.Calcular(Facturas, Comisiones, Antifraude, 2026, 12);
        Assert.Equal("Cliente B", d.TopClientes[0].Cliente);
        Assert.DoesNotContain(d.TopClientes, c => c.Cliente == "Cliente A" && c.TotalFacturado > 1160m);
    }
}
