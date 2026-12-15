namespace FiscaBT.Api.Servicios;

public record DatosEvaluacion(decimal Total, DateTime ClienteCreadoEn, DateTime Ahora, int FacturasUltimaHora, bool FolioDuplicado);
public record ResultadoAntifraude(int Score, List<string> Reglas, string Decision, bool Bloqueada);

public static class AntifraudeService
{
    public static ResultadoAntifraude Evaluar(DatosEvaluacion d)
    {
        var reglas = new List<string>();
        var score = 0;

        if (d.Total > 50000m) { score += 40; reglas.Add("Monto alto"); }
        if (d.ClienteCreadoEn <= d.Ahora && d.Ahora - d.ClienteCreadoEn < TimeSpan.FromDays(7)) { score += 20; reglas.Add("Cliente nuevo"); }
        if (d.FacturasUltimaHora > 3) { score += 30; reglas.Add("Velocidad"); }
        if (d.FolioDuplicado) { score += 50; reglas.Add("Folio duplicado"); }
        if (d.Total is 10000m or 50000m or 100000m) { score += 10; reglas.Add("Monto redondo sospechoso"); }

        var bloqueada = d.FolioDuplicado;
        var decision = (bloqueada || score >= 70) ? "RECHAZADA" : score >= 40 ? "REVISION" : "APROBADA";
        return new ResultadoAntifraude(score, reglas, decision, bloqueada);
    }
}
