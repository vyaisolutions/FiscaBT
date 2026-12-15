namespace FiscaBT.Api.Models;

public class Auditoria
{
    public int Id { get; set; }
    public string Quien { get; set; } = "";
    public string Accion { get; set; } = "";
    public string Detalle { get; set; } = "";
    public string Ip { get; set; } = "";
    public DateTime Cuando { get; set; } = DateTime.UtcNow;
}
