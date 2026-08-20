using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;

namespace NexusCol.Domain.Entities;

/// <summary>
/// Un paciente esperando que se libere un cupo para un servicio. Cuando se cancela una reserva de ese
/// servicio, se notifica (correo/SMS/WhatsApp) a los primeros de la lista — el agendamiento en sí lo
/// sigue haciendo el personal a mano, como cualquier otra reserva (ver ReservasController).
/// </summary>
public class ListaEspera : BaseTenantEntity
{
    public Guid ServicioId { get; set; }
    public ServicioReservable Servicio { get; set; } = null!;

    public Guid ClienteId { get; set; }

    /// <summary>Si el paciente solo puede ese día en particular. Null = cualquier día sirve.</summary>
    public DateOnly? FechaDeseada { get; set; }

    public EstadoListaEspera Estado { get; set; } = EstadoListaEspera.Activa;
    public DateTime? NotificadaUtc { get; set; }
    public string? Notas { get; set; }

    public Tenant Tenant { get; set; } = null!;
}
