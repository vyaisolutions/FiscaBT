namespace FiscaBT.Api.Servicios;

public static class Higiene
{
    public static bool TieneHtml(string? valor)
    {
        if (string.IsNullOrEmpty(valor)) return false;
        return valor.Contains('<') || valor.Contains('>');
    }
}

public class RateLimitService
{
    private readonly int _maximo;
    private readonly TimeSpan _ventana;
    private readonly Dictionary<string, Queue<DateTime>> _marcas = new();
    private readonly object _candado = new();

    public RateLimitService(int maximo = 100, TimeSpan? ventana = null)
    {
        _maximo = maximo;
        _ventana = ventana ?? TimeSpan.FromMinutes(1);
    }

    public bool Permitir(string ip, DateTime ahora)
    {
        lock (_candado)
        {
            if (!_marcas.TryGetValue(ip, out var cola))
            {
                cola = new Queue<DateTime>();
                _marcas[ip] = cola;
            }
            while (cola.Count > 0 && ahora - cola.Peek() > _ventana)
                cola.Dequeue();
            if (cola.Count >= _maximo) return false;
            cola.Enqueue(ahora);
            return true;
        }
    }
}
