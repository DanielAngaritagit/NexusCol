using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCol.Domain.Entities;

namespace NexusCol.Infrastructure.Persistence.Configurations;

public class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> builder)
    {
        builder.ToTable("Pagos");

        builder.Property(p => p.MetodoPago).HasMaxLength(60).IsRequired();
        builder.Property(p => p.ReferenciaTransaccion).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Subtotal).HasPrecision(12, 2);
        builder.Property(p => p.IvaMonto).HasPrecision(12, 2);
        builder.Property(p => p.PropinaMonto).HasPrecision(12, 2);
        builder.Property(p => p.Total).HasPrecision(12, 2);
        builder.Property(p => p.AseguradoraNombre).HasMaxLength(200);
        builder.Property(p => p.PorcentajeCubierto).HasPrecision(5, 2);
        builder.Property(p => p.MontoCubierto).HasPrecision(12, 2);
        builder.Property(p => p.Estado).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Pasarela).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.PayloadWebhook).HasColumnType("text");

        builder.HasIndex(p => p.ReferenciaTransaccion).IsUnique();
    }
}
