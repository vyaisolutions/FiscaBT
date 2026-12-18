using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FiscaBT.Api.Data;
using FiscaBT.Api.Servicios;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReportesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ReportesController(FiscaDbContext db) => _db = db;

    [HttpGet("total-por-cliente")]
    public async Task<ActionResult> TotalPorCliente()
    {
        var rows = await _db.Clientes
            .GroupJoin(_db.Facturas,
                c => c.Id,
                f => f.ClienteId,
                (c, facturas) => new
                {
                    ClienteId = c.Id,
                    c.Nombre,
                    TotalFacturas = facturas.Count(),
                    TotalFacturado = facturas.Sum(f => (double?)f.Total) ?? 0d,
                    TotalIva = facturas.Sum(f => (double?)f.Iva) ?? 0d
                })
            .OrderByDescending(x => x.TotalFacturado)
            .ToListAsync();
        var result = rows.Select(x => new TotalPorClienteDto(x.ClienteId, x.Nombre, x.TotalFacturas, (decimal)x.TotalFacturado, (decimal)x.TotalIva)).ToList();
        return Ok(result);
    }

    [HttpGet("total-por-mes")]
    public async Task<ActionResult> TotalPorMes(int? anio)
    {
        var year = anio ?? DateTime.UtcNow.Year;
        var rows = await _db.Facturas
            .Where(f => f.Fecha.Year == year)
            .GroupBy(f => new { f.Fecha.Year, f.Fecha.Month })
            .Select(g => new
            {
                Anio = g.Key.Year,
                Mes = g.Key.Month,
                TotalFacturas = g.Count(),
                TotalFacturado = g.Sum(f => (double)f.Total)
            })
            .OrderBy(x => x.Mes)
            .ToListAsync();
        var result = rows.Select(x => new TotalPorMesDto(x.Anio, x.Mes, x.TotalFacturas, (decimal)x.TotalFacturado)).ToList();
        return Ok(result);
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult> Dashboard(int? anio, int? mes)
    {
        var facturas = await _db.Facturas
            .Select(f => new FacturaDashboard(f.Id, f.Cliente != null ? f.Cliente.Nombre : "", f.Total, f.Fecha, f.Iva))
            .ToListAsync();
        var comisiones = await _db.Comisiones
            .Select(c => new ComisionDashboard(c.FacturaId, c.MontoComision, c.NetoComercio))
            .ToListAsync();
        var antifraude = await _db.Antifraude
            .Select(a => new AntifraudeDashboard(a.FacturaId, a.Decision))
            .ToListAsync();
        return Ok(DashboardService.Calcular(facturas, comisiones, antifraude, anio, mes));
    }

    // FIX 2 - Graficas ahora respetan el Mes/Año que eliges en el frontend
    [HttpGet("graficas")]
    public async Task<ActionResult> Graficas(int? anio, int? mes)
    {
        var facturas = await _db.Facturas
            .Select(f => new FacturaDashboard(f.Id, f.Cliente != null ? f.Cliente.Nombre : "", f.Total, f.Fecha, f.Iva))
            .ToListAsync();
        var comisiones = await _db.Comisiones
            .Select(c => new ComisionDashboard(c.FacturaId, c.MontoComision, c.NetoComercio))
            .ToListAsync();
        var abonos = await _db.Abonos.Select(a => new { a.Fecha, a.Monto }).ToListAsync();
        var cobradoPorMes = FiscaBT.Api.Servicios.DashboardCobroService.CobradoPorMes(abonos.Select(a => (a.Fecha, a.Monto)));
        var ahora = (anio.HasValue && mes.HasValue)
            ? new DateTime(anio.Value, mes.Value, 1)
            : DateTime.UtcNow;
        var grafica = DashboardGraficasService.Ultimos6Meses(facturas, comisiones, ahora)
            .Select(m => m with { Cobrado = cobradoPorMes.TryGetValue((m.Anio, m.Mes), out var c) ? c : 0m }).ToList();
        return Ok(grafica);
    }

    [HttpGet("gastos-categoria")]
    public async Task<ActionResult> GastosCategoria()
    {
        var gastos = await _db.Gastos.Select(g => new { g.Categoria, g.Monto }).ToListAsync();
        return Ok(DashboardGraficasService.AgruparGastos(gastos.Select(g => (g.Categoria, g.Monto))));
    }

    [HttpGet("gastos-resumen")]
    public async Task<ActionResult> GastosResumen()
    {
        var ahora = DateTime.UtcNow;
        var totalMes = (decimal)(await _db.Gastos.Where(g => g.Fecha.Year == ahora.Year && g.Fecha.Month == ahora.Month).SumAsync(g => (double?)g.Monto) ?? 0d);
        var porPagar = (decimal)(await _db.Gastos.Where(g => g.Estado == "Pendiente").SumAsync(g => (double?)g.Monto) ?? 0d);
        var facturado = (decimal)(await _db.Facturas.Where(f => f.Fecha.Year == ahora.Year && f.Fecha.Month == ahora.Month).SumAsync(f => (double?)f.Total) ?? 0d);
        return Ok(new { TotalGastosMes = totalMes, TotalPorPagar = porPagar, Utilidad = facturado - totalMes });
    }

    [HttpGet("cobro")]
    public async Task<ActionResult> Cobro()
    {
        var hoy = DateTime.UtcNow.Date;
        var en7 = hoy.AddDays(7);
        var facturas = await _db.Facturas.Include(f => f.Cliente).OrderBy(f => f.FechaVencimiento).ToListAsync();
        object Item(FiscaBT.Api.Models.Factura f) => new { f.Id, f.Folio, Cliente = f.Cliente != null ? f.Cliente.Nombre : "", f.Total, f.FechaVencimiento, f.EstadoCobro, f.FechaPago };
        return Ok(new
        {
            TotalPendientePorCobrar = facturas.Where(f => f.EstadoCobro != "Pagada").Sum(f => f.Total),
            TotalCobrado = facturas.Where(f => f.EstadoCobro == "Pagada").Sum(f => f.Total),
            PorVencer = facturas.Where(f => f.FechaVencimiento != null && f.FechaVencimiento >= hoy && f.FechaVencimiento <= en7 && f.EstadoCobro != "Pagada").Select(Item).ToList(),
            Vencidas = facturas.Where(f => f.FechaVencimiento != null && f.FechaVencimiento < hoy && f.EstadoCobro != "Pagada").Select(Item).ToList(),
            Pendientes = facturas.Where(f => f.EstadoCobro != "Pagada").Select(Item).ToList()
        });
    }

    [HttpGet("por-cobrar-urgente")]
    public async Task<ActionResult> PorCobrarUrgente()
    {
        var hoy = DateTime.UtcNow.Date;
        var en3 = hoy.AddDays(3);
        var pendientes = await _db.Facturas.Include(f => f.Cliente)
            .Where(f => f.EstadoCobro != "Pagada" && f.FechaVencimiento != null)
            .OrderBy(f => f.FechaVencimiento)
            .ToListAsync();
        object Item(FiscaBT.Api.Models.Factura f)
        {
            var dias = (f.FechaVencimiento!.Value.Date - hoy).Days;
            var marca = dias < 0 ? "VENCIDA" : dias <= 3 ? "POR_VENCER" : "AL_CORRIENTE";
            return new { f.Id, f.Folio, Cliente = f.Cliente != null ? f.Cliente.Nombre : "", f.Total, f.FechaVencimiento, DiasRestantes = dias, Marca = marca };
        };
        return Ok(new
        {
            Vencidas = pendientes.Count(f => f.FechaVencimiento < hoy),
            PorVencer3Dias = pendientes.Count(f => f.FechaVencimiento >= hoy && f.FechaVencimiento <= en3),
            Items = pendientes.Take(5).Select(Item).ToList()
        });
    }
    // FIX 2 - TotalNeto ahora cuenta TODAS las facturas, aunque no tengan Comision guardada
    [HttpGet("mensual")]
    public async Task<ActionResult> Mensual(int? anio, int? mes)
    {
        var year = anio ?? DateTime.UtcNow.Year;
        var month = mes ?? DateTime.UtcNow.Month;
        var facturas = await _db.Facturas.Where(f => f.Fecha.Year == year && f.Fecha.Month == month).ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();
        var comisiones = await _db.Comisiones.Where(c => ids.Contains(c.FacturaId)).ToListAsync();
        decimal totalGastos = 0m;
        string? advertencia = null;
        try
        {
            totalGastos = (decimal)(await _db.Gastos.Where(g => g.Fecha.Year == year && g.Fecha.Month == month).SumAsync(g => (double?)g.Monto) ?? 0d);
        }
        catch
        {
            advertencia = "No se pudieron sumar los gastos del mes; se muestran en 0.";
        }

        // Si la factura no tiene Comision guardada, la calculamos al vuelo con la misma formula
        decimal totalComisiones = 0m;
        decimal totalNeto = 0m;
        foreach (var f in facturas)
        {
            var c = comisiones.FirstOrDefault(x => x.FacturaId == f.Id);
            if (c != null)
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

        return Ok(new
        {
            Anio = year,
            Mes = month,
            TotalFacturado = facturas.Sum(f => f.Total),
            TotalIva = facturas.Sum(f => f.Iva),
            TotalComisiones = totalComisiones,
            TotalNeto = totalNeto,
            CantidadFacturas = facturas.Count,
            CantidadClientesNuevos = await _db.Clientes.CountAsync(c => c.CreadoEn.Year == year && c.CreadoEn.Month == month),
            TotalGastos = totalGastos,
            ComparativaMesAnterior = await Comparativa(year, month),
            Utilidad = facturas.Sum(f => f.Total) - totalGastos,
            Advertencia = advertencia
        });
    }

    private async Task<object> Comparativa(int year, int month)
    {
        var prev = new DateTime(year, month, 1).AddMonths(-1);
        var actual = (decimal)(await _db.Facturas.Where(f => f.Fecha.Year == year && f.Fecha.Month == month).SumAsync(f => (double?)f.Total) ?? 0d);
        var anterior = (decimal)(await _db.Facturas.Where(f => f.Fecha.Year == prev.Year && f.Fecha.Month == prev.Month).SumAsync(f => (double?)f.Total) ?? 0d);
        var cambio = anterior == 0 ? 0m : Math.Round((actual - anterior) / anterior * 100m, 2);
        return new { FacturadoEsteMes = actual, FacturadoMesAnterior = anterior, PorcentajeCambio = cambio };
    }

    [HttpGet("resumen")]
    public async Task<ActionResult> Resumen()
    {
        var totalClientes = await _db.Clientes.CountAsync();
        var totalFacturas = await _db.Facturas.CountAsync();
        var totalFacturado = (decimal)(await _db.Facturas.SumAsync(f => (double?)f.Total) ?? 0d);
        var totalIva = (decimal)(await _db.Facturas.SumAsync(f => (double?)f.Iva) ?? 0d);
        var promedio = totalFacturas > 0 ? totalFacturado / totalFacturas : 0m;
        return Ok(new ResumenDto(totalClientes, totalFacturas, totalFacturado, totalIva, promedio));
    }
}

public record TotalPorClienteDto(int ClienteId, string Nombre, int TotalFacturas, decimal TotalFacturado, decimal TotalIva);
public record TotalPorMesDto(int Anio, int Mes, int TotalFacturas, decimal TotalFacturado);
public record ResumenDto(int TotalClientes, int TotalFacturas, decimal TotalFacturado, decimal TotalIva, decimal PromedioFactura);