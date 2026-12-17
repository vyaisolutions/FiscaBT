using FiscaBT.Api.Servicios;
using Microsoft.Data.Sqlite;

namespace FiscaBT.Tests;

public class Fase14Tests : IDisposable
{
    private readonly string _tmp;

    public Fase14Tests()
    {
        _tmp = Path.Combine(Path.GetTempPath(), "f14-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tmp);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tmp, true); } catch { }
    }

    private static string CrearOrigen(string carpeta)
    {
        var origen = Path.Combine(carpeta, "origen.db");
        using var c = new SqliteConnection($"Data Source={origen}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE T (Id INTEGER PRIMARY KEY, N TEXT); INSERT INTO T (N) VALUES ('hola');";
        cmd.ExecuteNonQuery();
        return $"Data Source={origen}";
    }

    [Fact]
    public async Task CrearRespaldo_GeneraDbValida()
    {
        var cs = CrearOrigen(_tmp);
        var carpeta = Path.Combine(_tmp, "backups");
        var destino = await RespaldoService.CrearRespaldoAsync(cs, carpeta);
        Assert.True(File.Exists(destino));
        var header = new byte[16];
        using (var fs = File.OpenRead(destino)) fs.ReadExactly(header);
        Assert.Equal("SQLite format 3\0", System.Text.Encoding.ASCII.GetString(header));
        using var c = new SqliteConnection($"Data Source={destino}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM T";
        Assert.Equal(1L, cmd.ExecuteScalar());
    }

    [Fact]
    public async Task LimpiarViejos_ConservaUltimos7()
    {
        var cs = CrearOrigen(_tmp);
        var carpeta = Path.Combine(_tmp, "backups2");
        Directory.CreateDirectory(carpeta);
        for (int i = 0; i < 10; i++)
            File.WriteAllText(Path.Combine(carpeta, $"respaldo-2026010{i}-020000.db"), "x");
        RespaldoService.LimpiarViejos(carpeta, mantener: 7);
        Assert.Equal(7, Directory.GetFiles(carpeta, "respaldo-*.db").Length);
        Assert.False(File.Exists(Path.Combine(carpeta, "respaldo-20260100-020000.db")));
        Assert.True(File.Exists(Path.Combine(carpeta, "respaldo-20260109-020000.db")));
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData("respaldo-20261217-020000.db", true)]
    [InlineData("../respaldo-x.db", false)]
    [InlineData("respaldo-x.db/", false)]
    [InlineData("otro.db", false)]
    [InlineData("respaldo-x.txt", false)]
    [InlineData("", false)]
    public void NombreValido_FiltraPathTraversal(string nombre, bool esperado)
    {
        Assert.Equal(esperado, RespaldoService.NombreValido(nombre));
    }
}
