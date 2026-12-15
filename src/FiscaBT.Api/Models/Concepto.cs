namespace FiscaBT.Api.Models;

public class Concepto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public decimal Iva { get; set; } = 0.16m;
    public bool Activo { get; set; } = true;
    public int? ProductoId { get; set; }
}
