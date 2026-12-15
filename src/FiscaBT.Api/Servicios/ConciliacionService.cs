using System.Globalization;

namespace FiscaBT.Api.Servicios;

public record LineaConciliacion(string Folio, decimal Total, DateTime? Fecha, string Referencia);
public record FacturaResumen(int Id, string Folio, decimal Total);
public record ResultadoConciliacion(string Folio, int? FacturaId, decimal? TotalSistema, decimal? TotalArchivo, decimal Diferencia, string Estado, string Referencia);

public static class ConciliacionService
{
    public const string Conciliada = "CONCILIADA";
    public const string DiferenciaMonto = "DIFERENCIA MONTO";
    public const string FaltanteEnSistema = "FALTANTE EN SISTEMA";
    public const string FaltanteEnArchivo = "FALTANTE EN ARCHIVO";

    public static List<LineaConciliacion> ParsearCsv(string contenido)
    {
        var lineas = new List<LineaConciliacion>();
        foreach (var cruda in contenido.Split('\n'))
        {
            var linea = cruda.Trim();
            if (linea.Length == 0) continue;
            if (linea.StartsWith("folio,", StringComparison.OrdinalIgnoreCase)) continue;
            var p = linea.Split(',');
            if (p.Length < 4) continue;
            if (!decimal.TryParse(p[1].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var total)) continue;
            DateTime? fecha = DateTime.TryParse(p[2].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null;
            lineas.Add(new LineaConciliacion(p[0].Trim(), total, fecha, p[3].Trim()));
        }
        return lineas;
    }

    public static List<ResultadoConciliacion> Conciliar(IReadOnlyList<LineaConciliacion> lineas, IReadOnlyList<FacturaResumen> facturas)
    {
        var porFolio = facturas.GroupBy(f => f.Folio).ToDictionary(g => g.Key, g => g.First());
        var resultados = new List<ResultadoConciliacion>();
        foreach (var linea in lineas)
        {
            if (!porFolio.TryGetValue(linea.Folio, out var factura))
            {
                resultados.Add(new ResultadoConciliacion(linea.Folio, null, null, linea.Total, 0m, FaltanteEnSistema, linea.Referencia));
                continue;
            }
            var diferencia = CalculosFinancieros.Redondear(Math.Abs(factura.Total - linea.Total));
            var estado = diferencia > 0.01m ? DiferenciaMonto : Conciliada;
            resultados.Add(new ResultadoConciliacion(linea.Folio, factura.Id, factura.Total, linea.Total, diferencia, estado, linea.Referencia));
        }
        var foliosCsv = lineas.Select(l => l.Folio).ToHashSet();
        foreach (var factura in facturas.Where(f => !foliosCsv.Contains(f.Folio)))
            resultados.Add(new ResultadoConciliacion(factura.Folio, factura.Id, factura.Total, null, 0m, FaltanteEnArchivo, ""));
        return resultados;
    }
}
