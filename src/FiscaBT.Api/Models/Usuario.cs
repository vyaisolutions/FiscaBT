namespace FiscaBT.Api.Models;

public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Rol { get; set; } = "Usuario";
    public bool Activo { get; set; } = true;
    public int SesionVersion { get; set; } = 1;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}