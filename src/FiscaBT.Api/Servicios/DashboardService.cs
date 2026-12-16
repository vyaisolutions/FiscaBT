namespace FiscaBT.Api.Servicios;

public record FacturaDashboard(int Id, string ClienteNombre, decimal Total, DateTime Fecha, decimal Iva = 0m);
public record ComisionDashboard(int FacturaId, decimal MontoComision, decimal NetoComercio);
public record AntifraudeDashboard(int FacturaId, string Decision);
public record ClienteTop(string Cliente, int TotalFacturas, decimal TotalFacturado);
public record DashboardTotales(decimal TotalFacturado, decimal TotalComisiones, decimal TotalNeto, int TotalAntifraudeRechazadas, List<ClienteTop> TopClientes);

public static class DashboardService
{
    public static DashboardTotales Calcular(
        IReadOnlyList<FacturaDashboard> facturas,
        IReadOnlyList<ComisionDashboard> comisiones,
        IReadOnlyList<AntifraudeDashboard> antifraude,
        int? anio = null,
        int? mes = null)
    {
        var filtradas = facturas
            .Where(f => (anio == null || f.Fecha.Year == anio) && (mes == null || f.Fecha.Month == mes))
            .ToList();
        var ids = filtradas.Select(f => f.Id).ToHashSet();

        var totalFacturado = filtradas.Sum(f => f.Total);
        var comisionesFiltradas = comisiones.Where(c => ids.Contains(c.FacturaId)).ToList();
        var top = filtradas
            .GroupBy(f => f.ClienteNombre)
            .Select(g => new ClienteTop(g.Key, g.Count(), g.Sum(f => f.Total)))
            .OrderByDescending(x => x.TotalFacturado)
            .Take(5)
            .ToList();

        return new DashboardTotales(
            totalFacturado,
            comisionesFiltradas.Sum(c => c.MontoComision),
            comisionesFiltradas.Sum(c => c.NetoComercio),
            antifraude.Count(a => ids.Contains(a.FacturaId) && a.Decision == "RECHAZADA"),
            top);
    }
}
