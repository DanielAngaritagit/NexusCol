using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Infrastructure.Identity;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.NombreCompleto).HasMaxLength(200).IsRequired();
        builder.Property(u => u.NumeroDocumento).HasMaxLength(20).IsRequired();
        builder.Property(u => u.TipoDocumento).HasConversion<string>().HasMaxLength(10);

        builder.HasIndex(u => new { u.TenantId, u.TipoDocumento, u.NumeroDocumento }).IsUnique();
        builder.HasIndex(u => u.TenantId);
    }
}
