namespace FiscaBT.Api.Servicios;

public static class CalculosFinancieros
{
    public const decimal TasaMdr = 0.035m;
    public const decimal TasaIva = 0.16m;

    public static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static (decimal Iva, decimal Total) CalcularFactura(decimal subtotal)
    {
        var iva = Redondear(subtotal * TasaIva);
        return (iva, Redondear(subtotal + iva));
    }

    public static (decimal MontoComision, decimal IvaComision, decimal NetoComercio) CalcularComision(decimal totalFactura)
    {
        var monto = Redondear(totalFactura * TasaMdr);
        var iva = Redondear(monto * TasaIva);
        return (monto, iva, Redondear(totalFactura - monto - iva));
    }
}
