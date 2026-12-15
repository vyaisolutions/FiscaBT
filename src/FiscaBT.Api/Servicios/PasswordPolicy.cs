namespace FiscaBT.Api.Servicios;

public static class PasswordPolicy
{
    public static readonly HashSet<string> Bloqueadas = new(StringComparer.OrdinalIgnoreCase)
    {
        "123456", "123456789", "12345678", "12345", "qwerty",
        "password", "password1", "111111", "123123", "abc123",
        "letmein", "admin", "admin123", "Admin123!", "iloveyou",
        "dragon", "monkey", "welcome", "football", "changeme"
    };

    public static List<string> Validar(string? password)
    {
        var errores = new List<string>();
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            errores.Add("La contraseña debe tener al menos 8 caracteres");
        if (password == null || !password.Any(char.IsUpper))
            errores.Add("La contraseña debe tener al menos una mayúscula");
        if (password == null || !password.Any(char.IsDigit))
            errores.Add("La contraseña debe tener al menos un número");
        if (password != null && Bloqueadas.Contains(password))
            errores.Add("Esa contraseña es muy común, elige otra");
        return errores;
    }

    public static bool EsValida(string? password) => Validar(password).Count == 0;
}
