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
}