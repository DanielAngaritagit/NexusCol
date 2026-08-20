using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class ReservaConfiguration : IEntityTypeConfiguration<Reserva>
{
    public void Configure(EntityTypeBuilder<Reserva> builder)
    {
        builder.ToTable("Reservas");

        builder.Property(r => r.Notas).HasMaxLength(1000);
        builder.Property(r => r.MotivoCancelacion).HasMaxLength(500);
        builder.Property(r => r.Estado).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(r => r.Tenant)
            .WithMany(t => t.Reservas)
            .HasForeignKey(r => r.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Servicio)
            .WithMany(s => s.Reservas)
            .HasForeignKey(r => r.ServicioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Pago)
            .WithOne(p => p.Reserva)
            .HasForeignKey<Pago>(p => p.ReservaId)
            .OnDelete(DeleteBehavior.Cascade);

        // Índice clave para las consultas de solapamiento y de calendario (por tenant + operador + rango).
        builder.HasIndex(r => new { r.TenantId, r.OperadorId, r.FechaInicioUtc, r.FechaFinUtc });
        builder.HasIndex(r => new { r.TenantId, r.ClienteId });

        // El job de recordatorios (RecordatorioService) escanea TODOS los tenants por fecha/estado sin
        // filtrar por TenantId primero — este índice es el que usa esa consulta.
        builder.HasIndex(r => new { r.RecordatorioEnviadoUtc, r.Estado, r.FechaInicioUtc });
    }
}
