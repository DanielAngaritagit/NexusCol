using NexusCol.Domain.Common;

namespace NexusCol.Domain.Entities;

/// <summary>Un servicio que un tenant ofrece y que los clientes pueden reservar (ej: "Consulta general", "Control odontológico").</summary>
public class ServicioReservable : BaseTenantEntity
{
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public int DuracionMinutos { get; set; } = 30;
    public decimal Precio { get; set; }

    /// <summary>Null = usa el IVA por defecto del tenant.</summary>
    public decimal? IvaPorcentaje { get; set; }

    public bool Activo { get; set; } = true;

    public Tenant Tenant { get; set; } = null!;
    public ICollection<Reserva> Reservas { get; set; } = [];
}
