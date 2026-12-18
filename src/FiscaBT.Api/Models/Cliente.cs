namespace FiscaBT.Api.Models;

public class Cliente
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Rfc { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Notas { get; set; } = string.Empty;
    public int EmpresaId { get; set; } = 1;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
    public string? PortalToken { get; set; }
    public string RegimenFiscal { get; set; } = string.Empty;
    public string UsoCFDI { get; set; } = string.Empty;
    public string CodigoPostal { get; set; } = string.Empty;
}