using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class ConsentimientoAuditoriaConfiguration : IEntityTypeConfiguration<ConsentimientoAuditoria>
{
    public void Configure(EntityTypeBuilder<ConsentimientoAuditoria> builder)
    {
        builder.ToTable("ConsentimientosAuditoria");

        builder.Property(c => c.VersionPolitica).HasMaxLength(20).IsRequired();
        builder.Property(c => c.DireccionIp).HasMaxLength(45).IsRequired();
        builder.Property(c => c.UserAgent).HasMaxLength(500);

        // Auditoría inmutable: nunca se actualiza ni se borra un registro existente.
        builder.HasIndex(c => new { c.TenantId, c.UsuarioId });
    }
}
