namespace FiscaBT.Api.Models;

public class CuentaBancaria
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Banco { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }
}

public class Movimiento
{
    public int Id { get; set; }
    public int CuentaId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Monto { get; set; }
}
