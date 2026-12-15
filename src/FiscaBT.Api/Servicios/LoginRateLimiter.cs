namespace FiscaBT.Api.Servicios;

public class LoginRateLimiter
{
    public const int MaxIntentosFallidos = 5;
    public static readonly TimeSpan DuracionBloqueo = TimeSpan.FromMinutes(15);

    private readonly object _lock = new();
    private readonly Dictionary<string, (int Fallos, DateTime? BloqueadoHasta)> _intentos = new();

    public static string Clave(string ip, string email) => $"{ip}|{(email ?? "").Trim().ToLowerInvariant()}";

    public bool EstaBloqueado(string clave, DateTime ahora)
    {
        lock (_lock)
        {
            if (_intentos.TryGetValue(clave, out var e) && e.BloqueadoHasta is DateTime hasta)
            {
                if (ahora < hasta) return true;
                _intentos.Remove(clave);
            }
            return false;
        }
    }

    public bool RegistrarFallo(string clave, DateTime ahora)
    {
        lock (_lock)
        {
            var fallos = (_intentos.TryGetValue(clave, out var e) ? e.Fallos : 0) + 1;
            DateTime? hasta = fallos >= MaxIntentosFallidos ? ahora.Add(DuracionBloqueo) : null;
            _intentos[clave] = (fallos, hasta);
            return hasta != null;
        }
    }

    public void RegistrarExito(string clave)
    {
        lock (_lock) { _intentos.Remove(clave); }
    }
}
