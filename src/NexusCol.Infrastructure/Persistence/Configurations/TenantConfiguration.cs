using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");

        builder.Property(t => t.Nombre).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Nit).HasMaxLength(20).IsRequired();
        builder.Property(t => t.Slug).HasMaxLength(80).IsRequired();
        builder.Property(t => t.EmailContacto).HasMaxLength(256).IsRequired();
        builder.Property(t => t.TelefonoContacto).HasMaxLength(30);
        builder.Property(t => t.ZonaHoraria).HasMaxLength(60);
        builder.Property(t => t.ColorPrimarioHex).HasMaxLength(7);
        builder.Property(t => t.IvaPorcentajeDefecto).HasPrecision(5, 2);

        builder.HasIndex(t => t.Slug).IsUnique();
        builder.HasIndex(t => t.Nit).IsUnique();
    }
}
