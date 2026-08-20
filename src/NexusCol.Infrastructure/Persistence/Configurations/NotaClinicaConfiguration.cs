using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class NotaClinicaConfiguration : IEntityTypeConfiguration<NotaClinica>
{
    public void Configure(EntityTypeBuilder<NotaClinica> builder)
    {
        builder.ToTable("NotasClinicas");

        builder.Property(n => n.MotivoConsulta).HasMaxLength(500).IsRequired();
        builder.Property(n => n.DiagnosticoCie10).HasMaxLength(10);
        builder.Property(n => n.DiagnosticoDescripcion).HasMaxLength(300);
        builder.Property(n => n.Tratamiento).HasMaxLength(2000);
        builder.Property(n => n.Observaciones).HasMaxLength(2000);

        builder.HasOne(n => n.Tenant)
            .WithMany()
            .HasForeignKey(n => n.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.Reserva)
            .WithOne()
            .HasForeignKey<NotaClinica>(n => n.ReservaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Una nota por reserva.
        builder.HasIndex(n => n.ReservaId).IsUnique();

        // Consulta clave: historial clínico completo de un paciente, más reciente primero.
        builder.HasIndex(n => new { n.TenantId, n.PacienteId, n.CreatedAtUtc });
    }
}
