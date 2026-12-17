namespace FiscaBT.Api.Models;

public class Notificacion
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public bool Leida { get; set; }
}

public class ArchivoAdjunto
{
    public int Id { get; set; }
    public string EntidadTipo { get; set; } = string.Empty;
    public int EntidadId { get; set; }
    public string NombreArchivo { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

public class Comentario
{
    public int Id { get; set; }
    public string EntidadTipo { get; set; } = string.Empty;
    public int EntidadId { get; set; }
    public string Texto { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

public class ApiKey
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string ClaveHash { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public bool Activa { get; set; } = true;
}

public class Webhook
{
    public int Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Evento { get; set; } = "factura.creada";
    public bool Activo { get; set; } = true;
}

public class RecordatorioEnviado
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Canal { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public DateTime CreadaEn { get; set; } = DateTime.UtcNow;
}

public class ConfigValor
{
    public int Id { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
}

public class LinkCobro
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime Expira { get; set; }
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

public class ResumenIA
{
    public int Id { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

public class MesCerrado
{
    public int Id { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string CerradoPor { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
