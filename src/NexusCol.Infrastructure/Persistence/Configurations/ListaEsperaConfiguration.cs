using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class ListaEsperaConfiguration : IEntityTypeConfiguration<ListaEspera>
{
    public void Configure(EntityTypeBuilder<ListaEspera> builder)
    {
        builder.ToTable("ListasEspera");

        builder.Property(l => l.Notas).HasMaxLength(500);
        builder.Property(l => l.Estado).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(l => l.Tenant)
            .WithMany()
            .HasForeignKey(l => l.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Servicio)
            .WithMany()
            .HasForeignKey(l => l.ServicioId)
            .OnDelete(DeleteBehavior.Restrict);

        // La consulta al cancelar una reserva busca por tenant + servicio + estado, ordenando por antigüedad (FIFO).
        builder.HasIndex(l => new { l.TenantId, l.ServicioId, l.Estado, l.CreatedAtUtc });
    }
}
