namespace FiscaBT.Api.Models;

public class Antifraude
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public int Score { get; set; }
    public string ReglasDisparadas { get; set; } = "";
    public string Decision { get; set; } = "";
    public bool Bloqueada { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
