using FiscaBT.Api.Servicios;

namespace FiscaBT.Tests;

public class ConciliacionTests
{
    private static readonly List<FacturaResumen> Facturas = new()
    {
        new FacturaResumen(1, "F-002", 1160.00m),
        new FacturaResumen(2, "F-999", 500.00m)
    };

    [Fact]
    public void ParsearCsv_Ejemplo()
    {
        var lineas = ConciliacionService.ParsearCsv("folio,total,fecha,referencia\nF-002,1160.00,2026-12-15,REF123");
        var l = Assert.Single(lineas);
        Assert.Equal("F-002", l.Folio);
        Assert.Equal(1160.00m, l.Total);
        Assert.Equal("REF123", l.Referencia);
    }

    [Fact]
    public void Conciliada_Exacta()
    {
        var lineas = new List<LineaConciliacion> { new("F-002", 1160.00m, null, "REF123") };
        var r = ConciliacionService.Conciliar(lineas, Facturas).First(x => x.Folio == "F-002");
        Assert.Equal(ConciliacionService.Conciliada, r.Estado);
        Assert.Equal(0m, r.Diferencia);
    }

    [Fact]
    public void Diferencia_Monto()
    {
        var lineas = new List<LineaConciliacion> { new("F-002", 1150.00m, null, "REF123") };
        var r = ConciliacionService.Conciliar(lineas, Facturas).First(x => x.Folio == "F-002");
        Assert.Equal(ConciliacionService.DiferenciaMonto, r.Estado);
        Assert.Equal(10.00m, r.Diferencia);
    }

    [Fact]
    public void Faltante_EnSistema()
    {
        var lineas = new List<LineaConciliacion> { new("F-404", 100m, null, "REFX") };
        var r = ConciliacionService.Conciliar(lineas, Facturas).First(x => x.Folio == "F-404");
        Assert.Equal(ConciliacionService.FaltanteEnSistema, r.Estado);
        Assert.Null(r.FacturaId);
    }

    [Fact]
    public void Faltante_EnArchivo()
    {
        var lineas = new List<LineaConciliacion> { new("F-002", 1160.00m, null, "REF123") };
        var r = ConciliacionService.Conciliar(lineas, Facturas).First(x => x.Folio == "F-999");
        Assert.Equal(ConciliacionService.FaltanteEnArchivo, r.Estado);
        Assert.Null(r.TotalArchivo);
    }

    [Fact]
    public void Redondeo_001_Concilia_Y_002_Diferencia()
    {
        var con001 = ConciliacionService.Conciliar(
            new List<LineaConciliacion> { new("F-002", 1159.99m, null, "R") }, Facturas)
            .First(x => x.Folio == "F-002");
        Assert.Equal(0.01m, con001.Diferencia);
        Assert.Equal(ConciliacionService.Conciliada, con001.Estado);

        var con002 = ConciliacionService.Conciliar(
            new List<LineaConciliacion> { new("F-002", 1159.98m, null, "R") }, Facturas)
            .First(x => x.Folio == "F-002");
        Assert.Equal(0.02m, con002.Diferencia);
        Assert.Equal(ConciliacionService.DiferenciaMonto, con002.Estado);
    }
}
