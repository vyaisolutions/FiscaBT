using FiscaBT.Api.Servicios;

namespace FiscaBT.Tests;

public class CalculosFinancierosTests
{
    [Fact]
    public void Mdr_Es_0035()
    {
        Assert.Equal(0.035m, CalculosFinancieros.TasaMdr);
    }

    [Fact]
    public void Ejemplo_1160_Comision_Iva_Neto()
    {
        var (monto, iva, neto) = CalculosFinancieros.CalcularComision(1160m);
        Assert.Equal(40.60m, monto);
        Assert.Equal(6.50m, iva);
        Assert.Equal(1112.90m, neto);
    }

    [Fact]
    public void Factura_Iva16_Y_Total()
    {
        var (iva, total) = CalculosFinancieros.CalcularFactura(1000m);
        Assert.Equal(160.00m, iva);
        Assert.Equal(1160.00m, total);
    }

    [Fact]
    public void IvaComision_Es16_DeLaComision()
    {
        var (_, iva, _) = CalculosFinancieros.CalcularComision(1160m);
        Assert.Equal(Math.Round(40.60m * 0.16m, 2), iva);
    }

    [Theory]
    [InlineData(100.005, 100.01)]
    [InlineData(100.004, 100.00)]
    [InlineData(33.333, 33.33)]
    public void Redondeo_A2Decimales(decimal entrada, decimal esperado)
    {
        Assert.Equal(esperado, CalculosFinancieros.Redondear(entrada));
    }

    [Fact]
    public void Comision_RedondeaA2Decimales()
    {
        var (monto, iva, neto) = CalculosFinancieros.CalcularComision(333.33m);
        Assert.Equal(11.67m, monto);
        Assert.Equal(1.87m, iva);
        Assert.Equal(319.79m, neto);
    }
}

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("123456")]
    [InlineData("Admin123!")]
    [InlineData("password")]
    public void Bloquea_PasswordsFiltrados(string password)
    {
        Assert.False(PasswordPolicy.EsValida(password));
    }

    [Fact]
    public void Rechaza_Corta_SinMayuscula_SinNumero()
    {
        Assert.False(PasswordPolicy.EsValida("corta"));
        Assert.False(PasswordPolicy.EsValida("minuscula1"));
        Assert.False(PasswordPolicy.EsValida("MayusculaSinNumero"));
    }

    [Fact]
    public void Acepta_PasswordSegura()
    {
        Assert.True(PasswordPolicy.EsValida("Segura2026!"));
    }

    [Fact]
    public void Hay_20_Bloqueadas()
    {
        Assert.Equal(20, PasswordPolicy.Bloqueadas.Count);
    }
}

public class LoginRateLimiterTests
{
    [Fact]
    public void Bloquea_Tras5Fallos_Por15Min()
    {
        var limiter = new LoginRateLimiter();
        var clave = LoginRateLimiter.Clave("1.2.3.4", "a@test.com");
        var ahora = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 4; i++) Assert.False(limiter.RegistrarFallo(clave, ahora));
        Assert.True(limiter.RegistrarFallo(clave, ahora));
        Assert.True(limiter.EstaBloqueado(clave, ahora.AddMinutes(14)));
        Assert.False(limiter.EstaBloqueado(clave, ahora.AddMinutes(16)));
    }

    [Fact]
    public void Exito_LimpiaIntentos()
    {
        var limiter = new LoginRateLimiter();
        var clave = LoginRateLimiter.Clave("1.2.3.4", "a@test.com");
        var ahora = DateTime.UtcNow;
        limiter.RegistrarFallo(clave, ahora);
        limiter.RegistrarExito(clave);
        Assert.False(limiter.EstaBloqueado(clave, ahora));
    }
}
