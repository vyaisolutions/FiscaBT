namespace FiscaBT.Api.Models;

public class Gasto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public int ProveedorId { get; set; }
    public Proveedor? Proveedor { get; set; }
    public string Concepto { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string MetodoPago { get; set; } = string.Empty;
    public string Estado { get; set; } = "Pendiente";
    public int? CuentaId { get; set; }
    public int EmpresaId { get; set; } = 1;
}
