using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Infrastructure.Identity;

namespace NexusCol.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantProvider tenantProvider)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<ServicioReservable> Servicios => Set<ServicioReservable>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<ConsentimientoAuditoria> ConsentimientosAuditoria => Set<ConsentimientoAuditoria>();
    public DbSet<ListaEspera> ListasEspera => Set<ListaEspera>();
    public DbSet<NotaClinica> NotasClinicas => Set<NotaClinica>();
    public DbSet<Aseguradora> Aseguradoras => Set<Aseguradora>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // Aislamiento multi-tenant: toda entidad BaseTenantEntity solo ve las filas de su propio tenant.
        // Si no hay tenant resuelto (ej. SuperAdmin fuera de contexto), la comparación con null no matchea nada
        // y hay que usar IgnoreQueryFilters() explícitamente en las consultas administrativas globales.
        builder.Entity<Tenant>().ToTable("Tenants");
        builder.Entity<ServicioReservable>().HasQueryFilter(s => s.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<Reserva>().HasQueryFilter(r => r.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<Pago>().HasQueryFilter(p => p.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<ConsentimientoAuditoria>().HasQueryFilter(c => c.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<ListaEspera>().HasQueryFilter(l => l.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<NotaClinica>().HasQueryFilter(n => n.TenantId == tenantProvider.TenantIdActual);
        builder.Entity<Aseguradora>().HasQueryFilter(a => a.TenantId == tenantProvider.TenantIdActual);

        // Identity: nombres de tabla en español para consistencia con el resto del modelo.
        builder.Entity<ApplicationUser>().ToTable("Usuarios");
        builder.Entity<IdentityRole<Guid>>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UsuariosRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UsuariosClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UsuariosLogins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RolesClaims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UsuariosTokens");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AplicarAuditoria();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AplicarAuditoria();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AplicarAuditoria()
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAtUtc = DateTime.UtcNow;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAtUtc = DateTime.UtcNow;
                    break;
            }
        }

        // Autocompletar TenantId de entidades nuevas si no fue asignado y hay tenant resuelto en la petición actual.
        if (tenantProvider.TenantIdActual is { } tenantId)
        {
            foreach (var entry in ChangeTracker.Entries<BaseTenantEntity>())
            {
                if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
                {
                    entry.Entity.TenantId = tenantId;
                }
            }
        }
    }
}
