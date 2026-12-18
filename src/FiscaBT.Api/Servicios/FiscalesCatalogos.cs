namespace FiscaBT.Api.Servicios;

public static class FiscalesCatalogos
{
    public static readonly HashSet<string> UsosCFDI = new(StringComparer.OrdinalIgnoreCase)
    {
        "G01", "G02", "G03", "I01", "I02", "I03", "I04", "I05", "I06", "I07", "I08",
        "D01", "D02", "D03", "D04", "D05", "D06", "D07", "D08", "D09", "D10",
        "P01", "S01", "CP01", "CN01"
    };

    public static readonly HashSet<string> MetodosPago = new(StringComparer.OrdinalIgnoreCase) { "PUE", "PPD" };

    public static readonly HashSet<string> FormasPago = new(StringComparer.OrdinalIgnoreCase) { "01", "03", "04" };
}
