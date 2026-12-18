using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Api.Servicios;

public record AlertaItem(string Tipo, string Mensaje, decimal Monto);

public record TopEntry(string Nombre, decimal Total);

public static class AlertasService
{
    public static async Task<(List<AlertaItem> Alertas, List<TopEntry> TopDeudores, List<TopEntry> TopGastos)> GenerarAsync(FiscaDbContext db, DateTime hoy)
    {
        var alertas = new List<AlertaItem>();
        var facturas = await db.Facturas.Include(f => f.Cliente).Where(f => f.EstadoCobro != "Pagada").ToListAsync();
        var abonos = await db.Abonos.GroupBy(a => a.FacturaId).ToDictionaryAsync(g => g.Key, g => g.Sum(a => a.Monto));
        decimal Saldo(Factura f) => Math.Max(0m, f.Total - (abonos.TryGetValue(f.Id, out var a) ? a : 0m));

        var vencidas30 = facturas.Where(f => f.FechaVencimiento != null && f.FechaVencimiento < hoy.AddDays(-30)).ToList();
        if (vencidas30.Count > 0)
            alertas.Add(new AlertaItem("VENCIDA_30", $"{vencidas30.Count} facturas vencidas hace mas de 30 dias por ${vencidas30.Sum(Saldo):F2}", vencidas30.Sum(Saldo)));

        var porCliente = facturas.GroupBy(f => f.Cliente?.Nombre ?? "?")
            .Select(g => new TopEntry(g.Key, g.Sum(Saldo)))
            .Where(x => x.Total > 0).OrderByDescending(x => x.Total).ToList();
        foreach (var d in porCliente.Where(x => x.Total > 10000m))
            alertas.Add(new AlertaItem("DEUDOR_ALTO", $"Cliente {d.Nombre} debe ${d.Total:F2}", d.Total));

        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        var inicioAnt = inicioMes.AddMonths(-1);
        var mesAct = (decimal?)await db.Gastos.Where(g => g.Fecha >= inicioMes).SumAsync(g => (double?)g.Monto) ?? 0m;
        var mesAnt = (decimal?)await db.Gastos.Where(g => g.Fecha >= inicioAnt && g.Fecha < inicioMes).SumAsync(g => (double?)g.Monto) ?? 0m;
        if (mesAnt > 0 && mesAct > mesAnt * 1.5m)
            alertas.Add(new AlertaItem("GASTO_ALTO", $"Gastos subieron {Math.Round((mesAct - mesAnt) / mesAnt * 100m, 0):F0}% vs mes anterior (${mesAct:F2})", mesAct));

        var sinAbono = facturas.Where(f => f.Fecha < hoy.AddDays(-15) && !(abonos.TryGetValue(f.Id, out var a2) && a2 > 0)).ToList();
        if (sinAbono.Count > 0)
            alertas.Add(new AlertaItem("SIN_ABONO", $"{sinAbono.Count} facturas sin abono en 15 dias por ${sinAbono.Sum(Saldo):F2}", sinAbono.Sum(Saldo)));

        var topDeudores = porCliente.Take(5).ToList();
        var topGastos = (await db.Gastos.Where(g => g.Fecha >= inicioMes)
                .GroupBy(g => g.Categoria ?? "Otros")
                .Select(g => new { Cat = g.Key, Total = g.Sum(x => x.Monto) })
                .OrderByDescending(x => x.Total).Take(5).ToListAsync())
            .Select(x => new TopEntry(x.Cat, x.Total)).ToList();
        return (alertas, topDeudores, topGastos);
    }
}
