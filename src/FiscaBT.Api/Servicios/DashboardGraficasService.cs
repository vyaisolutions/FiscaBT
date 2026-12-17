namespace FiscaBT.Api.Servicios;

public record MesGrafica(int Anio, int Mes, decimal Ingresos, decimal Comisiones, decimal Iva = 0m, decimal Neto = 0m, decimal Cobrado = 0m);

public static class DashboardCobroService
{
    public static Dictionary<(int Anio, int Mes), decimal> CobradoPorMes(IEnumerable<(DateTime Fecha, decimal Monto)> abonos)
        => abonos.GroupBy(a => (a.Fecha.Year, a.Fecha.Month)).ToDictionary(g => g.Key, g => g.Sum(x => x.Monto));
}
public record GastoCategoria(string Categoria, decimal Total);

public static class DashboardGraficasService
{
    public static List<MesGrafica> Ultimos6Meses(
        IReadOnlyList<FacturaDashboard> facturas,
        IReadOnlyList<ComisionDashboard> comisiones,
        DateTime ahora)
    {
        var meses = new List<MesGrafica>();
        var inicio = new DateTime(ahora.Year, ahora.Month, 1).AddMonths(-5);
        for (var i = 0; i < 6; i++)
        {
            var mes = inicio.AddMonths(i);
            var delMes = facturas.Where(f => f.Fecha.Year == mes.Year && f.Fecha.Month == mes.Month).ToList();
            var ids = delMes.Select(f => f.Id).ToHashSet();
            var porComision = comisiones.Where(c => ids.Contains(c.FacturaId)).ToDictionary(c => c.FacturaId);
            decimal totalComisiones = 0m;
            decimal totalNeto = 0m;
            foreach (var f in delMes)
            {
                if (porComision.TryGetValue(f.Id, out var c))
                {
                    totalComisiones += c.MontoComision;
                    totalNeto += c.NetoComercio;
                }
                else
                {
                    var calc = CalculosFinancieros.CalcularComision(f.Total);
                    totalComisiones += calc.MontoComision;
                    totalNeto += calc.NetoComercio;
                }
            }
            meses.Add(new MesGrafica(
                mes.Year,
                mes.Month,
                delMes.Sum(f => f.Total),
                totalComisiones,
                delMes.Sum(f => f.Iva),
                totalNeto));
        }
        return meses;
    }

    public static List<GastoCategoria> AgruparGastos(IEnumerable<(string Categoria, decimal Monto)> gastos)
        => gastos
            .GroupBy(g => string.IsNullOrWhiteSpace(g.Categoria) ? "Sin categoria" : g.Categoria.Trim())
            .Select(g => new GastoCategoria(g.Key, g.Sum(x => x.Monto)))
            .OrderByDescending(x => x.Total)
            .ToList();
}
