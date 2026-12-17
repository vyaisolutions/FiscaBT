using Microsoft.Data.Sqlite;

namespace FiscaBT.Api.Servicios;

public static class RespaldoService
{
    public record InfoRespaldo(string Nombre, long PesoBytes, DateTime FechaUtc);

    public static string Carpeta(string contentRootPath)
    {
        var carpeta = Path.Combine(contentRootPath, "backups");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    public static async Task<string> CrearRespaldoAsync(string connectionString, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var nombre = $"respaldo-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db";
        var destino = Path.Combine(carpeta, nombre);
        using (var source = new SqliteConnection(connectionString))
        using (var dest = new SqliteConnection($"Data Source={destino};Pooling=false"))
        {
            await source.OpenAsync();
            await dest.OpenAsync();
            source.BackupDatabase(dest);
        }
        LimpiarViejos(carpeta);
        return destino;
    }

    public static void LimpiarViejos(string carpeta, int mantener = 7)
    {
        if (!Directory.Exists(carpeta)) return;
        var archivos = Directory.GetFiles(carpeta, "respaldo-*.db").OrderBy(f => f).ToList();
        foreach (var viejo in archivos.Take(Math.Max(0, archivos.Count - mantener)))
        {
            try { File.Delete(viejo); } catch { }
        }
    }

    public static List<InfoRespaldo> Listar(string carpeta)
    {
        if (!Directory.Exists(carpeta)) return new();
        return Directory.GetFiles(carpeta, "respaldo-*.db")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.Name)
            .Select(f => new InfoRespaldo(f.Name, f.Length, f.CreationTimeUtc))
            .ToList();
    }

    public static bool NombreValido(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return false;
        if (nombre.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
        if (nombre.Contains('/') || nombre.Contains('\\') || nombre.Contains("..")) return false;
        return nombre.StartsWith("respaldo-", StringComparison.OrdinalIgnoreCase)
            && nombre.EndsWith(".db", StringComparison.OrdinalIgnoreCase);
    }
}
