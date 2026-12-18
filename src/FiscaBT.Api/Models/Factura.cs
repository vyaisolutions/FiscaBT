using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace FiscaBT.Api.Models;

public class Factura
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public string Folio { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Pendiente";
    public DateTime? FechaVencimiento { get; set; }
    public string EstadoCobro { get; set; } = "Pendiente";
    public DateTime? FechaPago { get; set; }
    public string Notas { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int? ConceptoId { get; set; }
    public decimal DescuentoPorcentaje { get; set; }
    public bool EsRecurrente { get; set; }
    public string Frecuencia { get; set; } = string.Empty;
    public int EmpresaId { get; set; } = 1;
    public string FolioFiscal { get; set; } = string.Empty;
    public string MetodoPago { get; set; } = "PUE";
    public string FormaPago { get; set; } = "03";
    public string UsoCFDI { get; set; } = string.Empty;
}