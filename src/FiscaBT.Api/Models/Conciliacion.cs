namespace FiscaBT.Api.Models;

public class Conciliacion
{
    public int Id { get; set; }
    public string Folio { get; set; } = "";
    public int? FacturaId { get; set; }
    public decimal? TotalSistema { get; set; }
    public decimal? TotalArchivo { get; set; }
    public decimal Diferencia { get; set; }
    public string Estado { get; set; } = "";
    public string Referencia { get; set; } = "";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
