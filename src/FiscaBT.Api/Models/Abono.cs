namespace FiscaBT.Api.Models;

public class Abono
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public decimal Monto { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public string Metodo { get; set; } = "Efectivo";
}
