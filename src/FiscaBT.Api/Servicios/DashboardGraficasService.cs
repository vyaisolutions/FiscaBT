namespace FiscaBT.Api.Servicios;

public record MesGrafica(int Anio, int Mes, decimal Ingresos, decimal Comisiones);

public static class DashboardGraficasService
{
    public static List<MesGrafica> Ultimos6Meses(
        IReadOnlyList<FacturaDashboard> facturas,
        IReadOnlyList<ComisionDashboard> comisiones,
        DateTime ahora)
    {
        var porFactura = facturas.ToDictionary(f => f.Id);
        var meses = new List<MesGrafica>();
        var inicio = new DateTime(ahora.Year, ahora.Month, 1).AddMonths(-5);
        for (var i = 0; i < 6; i++)
        {
            var mes = inicio.AddMonths(i);
            var delMes = facturas.Where(f => f.Fecha.Year == mes.Year && f.Fecha.Month == mes.Month).ToList();
            var ids = delMes.Select(f => f.Id).ToHashSet();
            meses.Add(new MesGrafica(
                mes.Year,
                mes.Month,
                delMes.Sum(f => f.Total),
                comisiones.Where(c => ids.Contains(c.FacturaId)).Sum(c => c.MontoComision)));
        }
        return meses;
    }
}
