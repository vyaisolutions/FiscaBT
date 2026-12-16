namespace FiscaBT.Api.Servicios;

public record MesGrafica(int Anio, int Mes, decimal Ingresos, decimal Comisiones, decimal Iva = 0m, decimal Neto = 0m);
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
            var coms = comisiones.Where(c => ids.Contains(c.FacturaId)).ToList();
            meses.Add(new MesGrafica(
                mes.Year,
                mes.Month,
                delMes.Sum(f => f.Total),
                coms.Sum(c => c.MontoComision),
                delMes.Sum(f => f.Iva),
                coms.Sum(c => c.NetoComercio)));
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
