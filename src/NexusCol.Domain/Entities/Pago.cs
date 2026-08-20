using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;

namespace NexusCol.Domain.Entities;

/// <summary>Pago simulado de una reserva, con estados calcados de los flujos reales de Epayco/Wompi (Pendiente/Aprobado/Rechazado).</summary>
public class Pago : BaseTenantEntity
{
    public Guid ReservaId { get; set; }
    public Reserva Reserva { get; set; } = null!;

    public PasarelaPago Pasarela { get; set; }
    public string MetodoPago { get; set; } = string.Empty; // ej: "PSE", "Tarjeta de crédito", "Nequi"

    public decimal Subtotal { get; set; }
    public decimal IvaMonto { get; set; }
    public decimal PropinaMonto { get; set; }
    public decimal Total { get; set; }

    /// <summary>Aseguradora del paciente al momento del pago (snapshot: si luego cambia de EPS, esta transacción no se ve afectada). Null = particular.</summary>
    public Guid? AseguradoraId { get; set; }
    public string? AseguradoraNombre { get; set; }
    public decimal PorcentajeCubierto { get; set; }
    public decimal MontoCubierto { get; set; }

    public EstadoPago Estado { get; set; } = EstadoPago.Pendiente;

    /// <summary>Referencia/ID de transacción que devolvería la pasarela real, usada para conciliar el webhook.</summary>
    public string ReferenciaTransaccion { get; set; } = string.Empty;

    /// <summary>Payload crudo (JSON) recibido en el webhook simulado, guardado para auditoría/depuración.</summary>
    public string? PayloadWebhook { get; set; }

    public DateTime? FechaConfirmacionUtc { get; set; }

    public Tenant Tenant { get; set; } = null!;
}
