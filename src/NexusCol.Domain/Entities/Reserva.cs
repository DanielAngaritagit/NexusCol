using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;

namespace NexusCol.Domain.Entities;

/// <summary>Una cita/reserva de un cliente para un servicio, dentro de un rango horario. Unidad central del sistema.</summary>
public class Reserva : BaseTenantEntity
{
    public Guid ServicioId { get; set; }
    public ServicioReservable Servicio { get; set; } = null!;

    /// <summary>Id del ApplicationUser (rol Cliente) que reservó. Sin navegación directa: Identity vive en Infrastructure.</summary>
    public Guid ClienteId { get; set; }

    /// <summary>Id del ApplicationUser (rol Operador) asignado a atender la cita. Puede quedar sin asignar hasta confirmarse.</summary>
    public Guid? OperadorId { get; set; }

    public DateTime FechaInicioUtc { get; set; }
    public DateTime FechaFinUtc { get; set; }

    public EstadoReserva Estado { get; set; } = EstadoReserva.Pendiente;
    public string? Notas { get; set; }
    public string? MotivoCancelacion { get; set; }

    /// <summary>Momento en que se envió el recordatorio previo a la cita (correo/SMS/WhatsApp). Null = todavía no se le envió.</summary>
    public DateTime? RecordatorioEnviadoUtc { get; set; }

    public Tenant Tenant { get; set; } = null!;
    public Pago? Pago { get; set; }

    /// <summary>Verifica si este rango horario se solapa con otro. Usado por la regla de negocio anti-doble-reserva.</summary>
    public bool SeSolapaCon(DateTime otroInicioUtc, DateTime otroFinUtc)
        => FechaInicioUtc < otroFinUtc && otroInicioUtc < FechaFinUtc;
}
