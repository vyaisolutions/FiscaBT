using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly FiscaDbContext _db;
    private readonly IConfiguration _config;
    public AuthController(FiscaDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpPost("register")]
    public async Task<ActionResult> Register(RegisterDto dto)
    {
        if (dto.Password == null || dto.Password.Length < 6)
            return BadRequest("La contraseña debe tener al menos 6 caracteres");
        if (await _db.Usuarios.AnyAsync(u => u.Email == dto.Email))
            return BadRequest("Ya existe ese email");

        var usuario = new Usuario
        {
            Nombre = dto.Nombre,
            Email = dto.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            Rol = "Usuario"
        };
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        return Ok(new { usuario.Id, usuario.Email, usuario.Nombre });
    }

    [HttpPost("login")]
    public async Task<ActionResult> Login(LoginDto dto)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (usuario == null || !BCrypt.Net.BCrypt.Verify(dto.Password, usuario.PasswordHash))
            return Unauthorized("Email o contraseña incorrectos");

        var token = GenerarToken(usuario);
        return Ok(new { token, usuario.Nombre, usuario.Email, usuario.Rol });
    }

    [HttpPost("make-admin")]
    public async Task<ActionResult> MakeAdmin(MakeAdminDto dto)
    {
        var existeAdmin = await _db.Usuarios.AnyAsync(u => u.Rol == "Admin");
        if (existeAdmin && !(User.Identity?.IsAuthenticated ?? false))
            return Unauthorized();
        if (existeAdmin && !User.IsInRole("Admin"))
            return Forbid();

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (usuario == null) return NotFound("Usuario no encontrado");
        usuario.Rol = "Admin";
        await _db.SaveChangesAsync();
        return Ok(new { usuario.Id, usuario.Email, usuario.Nombre, usuario.Rol });
    }

    private string GenerarToken(Usuario u)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new Claim(ClaimTypes.Email, u.Email),
            new Claim(ClaimTypes.Role, u.Rol)
        };
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public record RegisterDto(string Nombre, string Email, string Password);
public record LoginDto(string Email, string Password);
public record MakeAdminDto(string Email);
