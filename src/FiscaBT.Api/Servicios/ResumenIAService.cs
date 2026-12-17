using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FiscaBT.Api.Servicios;

public static class ResumenIAService
{
    public static async Task<string> GenerarAsync(FiscaDbContext db, int anio, int mes)
    {
        var ant = mes == 1 ? (anio - 1, 12) : (anio, mes - 1);
        var facMes = await db.Facturas.Include(f => f.Cliente)
            .Where(f => f.Fecha.Year == anio && f.Fecha.Month == mes).ToListAsync();
        var facAnt = await db.Facturas
            .Where(f => f.Fecha.Year == ant.Item1 && f.Fecha.Month == ant.Item2).ToListAsync();
        var gasMes = await db.Gastos
            .Where(g => g.Fecha.Year == anio && g.Fecha.Month == mes).ToListAsync();
        var gasAnt = await db.Gastos
            .Where(g => g.Fecha.Year == ant.Item1 && g.Fecha.Month == ant.Item2).ToListAsync();

        var lineas = new List<string> { $"Resumen {anio}-{mes:D2}" };
        if (facMes.Count == 0)
        {
            lineas.Add("Sin facturas este mes, crea la primera desde Facturas.");
            lineas.Add($"Recomendacion 1: registra tu primera factura de {mes:D2}/{anio}.");
            lineas.Add("Recomendacion 2: importa tus clientes para facturar mas rapido.");
            lineas.Add("Recomendacion 3: revisa gastos pendientes en Cuentas por Pagar.");
            return string.Join("\n", lineas);
        }

        var facturado = facMes.Sum(f => f.Total);
        var cobrado = facMes.Where(f => f.EstadoCobro == "Pagada").Sum(f => f.Total);
        var pctCobrado = facturado > 0 ? Math.Round(cobrado / facturado * 100m, 1) : 0m;
        var top = facMes.GroupBy(f => f.Cliente?.Nombre ?? "?")
            .Select(g => new { Nombre = g.Key, Total = g.Sum(f => f.Total) })
            .OrderByDescending(x => x.Total).First();
        var gastoTop = gasMes.Count == 0 ? null :
            gasMes.GroupBy(g => g.Categoria ?? "Otros")
                .Select(g => new { Cat = g.Key, Total = g.Sum(x => x.Monto) })
                .OrderByDescending(x => x.Total).First();

        lineas.Add($"Facturado: ${facturado:F2} en {facMes.Count} facturas.");
        lineas.Add($"Cliente top: {top.Nombre} con ${top.Total:F2}.");
        lineas.Add($"Cobrado: {pctCobrado:F1}% (${cobrado:F2} de ${facturado:F2}).");
        lineas.Add(gastoTop == null
            ? "Sin gastos registrados este mes."
            : $"Gasto top: {gastoTop.Cat} con ${gastoTop.Total:F2}.");

        var factAnt = facAnt.Sum(f => f.Total);
        if (factAnt > 0)
        {
            var cambio = Math.Round((facturado - factAnt) / factAnt * 100m, 1);
            lineas.Add(cambio >= 0
                ? $"Comparativa: subio {cambio:F1}% vs mes anterior (${factAnt:F2})."
                : $"Comparativa: bajo {Math.Abs(cambio):F1}% vs mes anterior (${factAnt:F2}).");
        }
        else
        {
            lineas.Add("Comparativa: sin datos del mes anterior.");
        }

        var recs = new List<string>();
        var hoy = DateTime.Today;
        var vencidas = facMes.Where(f => f.EstadoCobro != "Pagada" && f.FechaVencimiento != null && f.FechaVencimiento < hoy).ToList();
        if (vencidas.Count > 0)
            recs.Add($"Tienes {vencidas.Count} facturas vencidas por ${vencidas.Sum(f => f.Total):F2}, mandales WhatsApp.");
        if (gastoTop != null)
        {
            var antCat = gasAnt.Where(g => (g.Categoria ?? "Otros") == gastoTop.Cat).Sum(g => g.Monto);
            if (antCat > 0 && gastoTop.Total > antCat * 1.2m)
                recs.Add($"Tu gasto de {gastoTop.Cat.ToLower()} subio {Math.Round((gastoTop.Total - antCat) / antCat * 100m, 0):F0}%, revisalo.");
        }
        var pendiente = facturado - cobrado;
        if (pendiente > 0)
            recs.Add($"Tienes ${pendiente:F2} pendiente por cobrar, prioriza las vencidas.");
        if (pctCobrado >= 90)
            recs.Add("Cobranza excelente este mes, manten el ritmo.");
        if (recs.Count == 0)
            recs.Add("Todo bajo control este mes.");
        for (int i = 0; i < Math.Min(3, recs.Count); i++)
            lineas.Add($"Recomendacion {i + 1}: {recs[i]}");

        return string.Join("\n", lineas);
    }
}
