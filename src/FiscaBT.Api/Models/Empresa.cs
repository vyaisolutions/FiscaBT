namespace FiscaBT.Api.Models;

public class Empresa
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "FiscaBT";
    public string Rfc { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Logo { get; set; } = string.Empty;
}
