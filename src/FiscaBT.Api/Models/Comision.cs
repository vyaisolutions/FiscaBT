namespace FiscaBT.Api.Models;
public class Comision
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public decimal TotalFactura { get; set; }
    public decimal PorcentajeMdr { get; set; } = 0.035m;
    public decimal MontoComision { get; set; }
    public decimal IvaComision { get; set; }
    public decimal NetoComercio { get; set; }
    public DateTime FechaCalculo { get; set; } = DateTime.UtcNow;
}