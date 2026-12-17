using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Data;

public class FiscaDbContext : DbContext
{
    public FiscaDbContext(DbContextOptions<FiscaDbContext> options) : base(options) { }

    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Comision> Comisiones { get; set; }
    public DbSet<Auditoria> Auditoria => Set<Auditoria>();
    public DbSet<TokenRevocado> TokensRevocados => Set<TokenRevocado>();
    public DbSet<Antifraude> Antifraude => Set<Antifraude>();
    public DbSet<Conciliacion> Conciliacion => Set<Conciliacion>();
    public DbSet<Cotizacion> Cotizaciones => Set<Cotizacion>();
    public DbSet<Concepto> Conceptos => Set<Concepto>();
    public DbSet<Abono> Abonos => Set<Abono>();
    public DbSet<NotaCredito> NotasCredito => Set<NotaCredito>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Gasto> Gastos => Set<Gasto>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<AjusteStock> AjustesStock => Set<AjusteStock>();
    public DbSet<CuentaBancaria> CuentasBancarias => Set<CuentaBancaria>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<ArchivoAdjunto> ArchivosAdjuntos => Set<ArchivoAdjunto>();
    public DbSet<Comentario> Comentarios => Set<Comentario>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Webhook> Webhooks => Set<Webhook>();
    public DbSet<RecordatorioEnviado> RecordatoriosEnviados => Set<RecordatorioEnviado>();
    public DbSet<ConfigValor> ConfigValores => Set<ConfigValor>();
    public DbSet<MesCerrado> MesesCerrados => Set<MesCerrado>();
    public DbSet<LinkCobro> LinksCobro => Set<LinkCobro>();
    public DbSet<ResumenIA> ResumenesIA => Set<ResumenIA>();
}