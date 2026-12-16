using FiscaBT.Api.Servicios;

namespace FiscaBT.Tests;

public class GraficasTests
{
    [Fact]
    public void Ultimos6Meses_IncluyeIvaYNeto()
    {
        var facturas = new List<FacturaDashboard>
        {
            new(1, "A", 1160m, new DateTime(2026, 12, 10), 160m),
            new(2, "B", 2320m, new DateTime(2026, 12, 11), 320m)
        };
        var comisiones = new List<ComisionDashboard>
        {
            new(1, 40.60m, 1112.90m),
            new(2, 81.20m, 2225.80m)
        };
        var meses = DashboardGraficasService.Ultimos6Meses(facturas, comisiones, new DateTime(2026, 12, 15));
        var dic = meses.Single(m => m.Anio == 2026 && m.Mes == 12);
        Assert.Equal(3480m, dic.Ingresos);
        Assert.Equal(480m, dic.Iva);
        Assert.Equal(121.80m, dic.Comisiones);
        Assert.Equal(3338.70m, dic.Neto);
        Assert.Equal(6, meses.Count);
    }

    [Fact]
    public void Ultimos6Meses_SinComisionGuardada_CalculaNetoAlVuelo()
    {
        var facturas = new List<FacturaDashboard>
        {
            new(1, "A", 1160m, new DateTime(2026, 12, 10), 160m)
        };
        var meses = DashboardGraficasService.Ultimos6Meses(facturas, new List<ComisionDashboard>(), new DateTime(2026, 12, 1));
        var dic = meses.Single(m => m.Anio == 2026 && m.Mes == 12);
        Assert.Equal(1160m, dic.Ingresos);
        Assert.Equal(40.60m, dic.Comisiones);
        Assert.Equal(1112.90m, dic.Neto);
        Assert.True(meses.Where(m => !(m.Anio == 2026 && m.Mes == 12)).All(m => m.Ingresos == 0m));
    }

    [Fact]
    public void AgruparGastos_SumaPorCategoria()
    {
        var gastos = new List<(string, decimal)>
        {
            ("Renta", 1000m), ("Renta", 500m), ("Servicios", 200m), ("", 50m)
        };
        var r = DashboardGraficasService.AgruparGastos(gastos);
        Assert.Equal(1500m, r[0].Total);
        Assert.Equal("Renta", r[0].Categoria);
        Assert.Equal("Sin categoria", r.Single(x => x.Total == 50m).Categoria);
    }
}
