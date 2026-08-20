using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class AseguradoraConfiguration : IEntityTypeConfiguration<Aseguradora>
{
    public void Configure(EntityTypeBuilder<Aseguradora> builder)
    {
        builder.ToTable("Aseguradoras");

        builder.Property(a => a.Nombre).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Nit).HasMaxLength(20).IsRequired();
        builder.Property(a => a.PorcentajeCobertura).HasPrecision(5, 2);

        builder.HasOne(a => a.Tenant)
            .WithMany()
            .HasForeignKey(a => a.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.TenantId, a.Nit }).IsUnique();
    }
}
