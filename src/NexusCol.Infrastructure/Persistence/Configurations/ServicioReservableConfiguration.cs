using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class ServicioReservableConfiguration : IEntityTypeConfiguration<ServicioReservable>
{
    public void Configure(EntityTypeBuilder<ServicioReservable> builder)
    {
        builder.ToTable("Servicios");

        builder.Property(s => s.Nombre).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Descripcion).HasMaxLength(1000);
        builder.Property(s => s.Precio).HasPrecision(12, 2);
        builder.Property(s => s.IvaPorcentaje).HasPrecision(5, 2);

        builder.HasOne(s => s.Tenant)
            .WithMany(t => t.Servicios)
            .HasForeignKey(s => s.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.TenantId, s.Activo });
    }
}
