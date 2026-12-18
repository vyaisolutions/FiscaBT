using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;
using FiscaBT.Api.Servicios;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    public const string CookieNombre = "fisca_auth";
    private readonly FiscaDbContext _db;
    private readonly IConfiguration _config;
    private readonly LoginRateLimiter _limiter;
    public AuthController(FiscaDbContext db, IConfiguration config, LoginRateLimiter limiter)
    {
        _db = db;
        _config = config;
        _limiter = limiter;
    }

    private string Ip => HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "desconocida";

    private async Task Auditar(string quien, string accion, string detalle = "")
    {
        try
        {
            _db.Auditoria.Add(new Auditoria { Quien = quien, Accion = accion, Detalle = detalle, Ip = Ip, Cuando = DateTime.UtcNow });
            await _db.SaveChangesAsync();
        }
        catch { /* La auditoría no debe tumbar el login en un demo */ }
    }

    [HttpPost("register")]
    public async Task<ActionResult> Register(RegisterDto dto)
    {
        var errores = PasswordPolicy.Validar(dto.Password);
        if (errores.Count > 0)
            return BadRequest(string.Join(" ", errores));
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
        await Auditar(dto.Email, "REGISTER");
        return Ok(new { usuario.Id, usuario.Email, usuario.Nombre });
    }

    [HttpPost("login")]
    public async Task<ActionResult> Login(LoginDto dto)
    {
        var clave = LoginRateLimiter.Clave(Ip, dto.Email);
        if (_limiter.EstaBloqueado(clave, DateTime.UtcNow))
            return StatusCode(429, "Demasiados intentos, espera 15 min");

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (usuario != null && !usuario.Activo)
            return Unauthorized("Usuario desactivado");
        if (usuario == null || !BCrypt.Net.BCrypt.Verify(dto.Password, usuario.PasswordHash))
        {
            var bloqueado = _limiter.RegistrarFallo(clave, DateTime.UtcNow);
            await Auditar(dto.Email, "LOGIN_FALLIDO", bloqueado ? "Bloqueado 15 min" : "Password incorrecto");
            if (bloqueado) return StatusCode(429, "Demasiados intentos, espera 15 min");
            return Unauthorized("Email o contraseña incorrectos");
        }

        _limiter.RegistrarExito(clave);
        var expira = DateTime.UtcNow.AddHours(8);
        var token = GenerarToken(usuario, expira);
        Response.Cookies.Append(CookieNombre, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = true,
            Expires = expira,
            Path = "/",
            IsEssential = true
        });
        await Auditar(usuario.Email, "LOGIN");
        return Ok(new { usuario.Nombre, usuario.Email, usuario.Rol });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("crear-operador")]
    public async Task<ActionResult> CrearOperador(CrearOperadorDto dto)
    {
        var errores = PasswordPolicy.Validar(dto.Password);
        if (errores.Count > 0)
            return BadRequest(string.Join(" ", errores));
        if (await _db.Usuarios.AnyAsync(u => u.Email == dto.Email))
            return BadRequest("Ya existe ese email");
        var usuario = new Usuario
        {
            Nombre = string.IsNullOrWhiteSpace(dto.Nombre) ? dto.Email : dto.Nombre,
            Email = dto.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            Rol = "Operador"
        };
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        await Auditar(User?.FindFirst(ClaimTypes.Email)?.Value ?? "admin", "CREAR_OPERADOR", dto.Email);
        return Ok(new { usuario.Id, usuario.Email, usuario.Nombre, usuario.Rol });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var email = User?.FindFirst(ClaimTypes.Email)?.Value;
        var usuario = email == null ? null : await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        if (usuario == null) return Unauthorized();
        if (!BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, usuario.PasswordHash))
            return BadRequest("El password actual es incorrecto");
        var errores = PasswordPolicy.Validar(dto.NewPassword);
        if (errores.Count > 0)
            return BadRequest(string.Join(" ", errores));
        usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        if (dto.CerrarTodasLasSesiones)
        {
            usuario.SesionVersion++;
            Response.Cookies.Delete(CookieNombre, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = true, Path = "/" });
        }
        await _db.SaveChangesAsync();
        await Auditar(usuario.Email, "CHANGE_PASSWORD");
        return Ok(new { mensaje = "Password actualizado" });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult> Me()
    {
        var email = User?.FindFirst(ClaimTypes.Email)?.Value;
        var usuario = email == null ? null : await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        if (usuario == null) return Unauthorized();
        return Ok(new { usuario.Nombre, usuario.Email, usuario.Rol });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<ActionResult> Logout()
    {
        var jti = User?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        var email = User?.FindFirst(ClaimTypes.Email)?.Value ?? "desconocido";
        if (!string.IsNullOrEmpty(jti) && !await _db.TokensRevocados.AnyAsync(t => t.Jti == jti))
        {
            var expUnix = User?.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;
            var expira = expUnix != null && long.TryParse(expUnix, out var s)
                ? DateTimeOffset.FromUnixTimeSeconds(s).UtcDateTime
                : DateTime.UtcNow.AddHours(8);
            _db.TokensRevocados.Add(new TokenRevocado { Jti = jti, Usuario = email, Expira = expira, RevocadoEn = DateTime.UtcNow });
            await _db.SaveChangesAsync();
        }
        Response.Cookies.Delete(CookieNombre, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = true, Path = "/" });
        await Auditar(email, "LOGOUT");
        return Ok(new { mensaje = "Sesión cerrada" });
    }

    [HttpPost("make-admin")]
    public async Task<ActionResult> MakeAdmin(MakeAdminDto dto)
    {
        // Bootstrap: sin Admin se permite sin token. Con Admin, solo Admin (servidor, no frontend).
        var existeAdmin = await _db.Usuarios.AnyAsync(u => u.Rol == "Admin");
        if (existeAdmin && !(User.Identity?.IsAuthenticated ?? false))
            return Unauthorized();
        if (existeAdmin && !User.IsInRole("Admin"))
            return Forbid();

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (usuario == null) return NotFound("Usuario no encontrado");
        usuario.Rol = "Admin";
        await _db.SaveChangesAsync();
        await Auditar(User?.FindFirst(ClaimTypes.Email)?.Value ?? "bootstrap", "MAKE_ADMIN", dto.Email);
        return Ok(new { usuario.Id, usuario.Email, usuario.Nombre, usuario.Rol });
    }

    [Authorize]
    [HttpGet("sesion")]
    public ActionResult Sesion()
    {
        if (!Request.Cookies.TryGetValue(CookieNombre, out var token) || string.IsNullOrWhiteSpace(token))
            return Unauthorized();
        DateTime expira;
        try
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
            expira = jwt.ValidTo;
        }
        catch { return Unauthorized(); }
        var minutos = Math.Max(0, (int)Math.Ceiling((expira - DateTime.UtcNow).TotalMinutes));
        var email = User?.FindFirst(ClaimTypes.Email)?.Value ?? "";
        var rol = User?.FindFirst(ClaimTypes.Role)?.Value ?? "";
        return Ok(new { email, rol, expiraEnMinutos = minutos });
    }

    private string GenerarToken(Usuario u, DateTime expira)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new Claim(ClaimTypes.Email, u.Email),
            new Claim(ClaimTypes.Role, u.Rol),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("sv", u.SesionVersion.ToString())
        };
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: expira,
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public record RegisterDto(string Nombre, string Email, string Password);
public record LoginDto(string Email, string Password);
public record MakeAdminDto(string Email);
public record ChangePasswordDto(string CurrentPassword, string NewPassword, bool CerrarTodasLasSesiones = false);
public record CrearOperadorDto(string Email, string Password, string? Nombre);
