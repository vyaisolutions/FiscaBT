namespace FiscaBT.Api.Models;

public class TokenRevocado
{
    public int Id { get; set; }
    public string Jti { get; set; } = "";
    public string Usuario { get; set; } = "";
    public DateTime Expira { get; set; }
    public DateTime RevocadoEn { get; set; } = DateTime.UtcNow;
}
