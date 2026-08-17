using NexusCol.Domain.Enums;

namespace NexusCol.Application.DTOs;

public class CheckoutRequest
{
    public Guid ReservaId { get; set; }
    public PasarelaPago Pasarela { get; set; }
    public string MetodoPago { get; set; } = "Tarjeta de crédito";
    public decimal PropinaMonto { get; set; }
    public bool AceptaHabeasData { get; set; }
}

public class CheckoutResumenDto
{
    public Guid ReservaId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal IvaMonto { get; set; }
    public decimal PropinaMonto { get; set; }
    public decimal Total { get; set; }
}

/// <summary>Payload que simula la notificación (webhook) que Epayco/Wompi enviarían al confirmar/rechazar un pago.</summary>
public class WebhookPasarelaPayload
{
    public string ReferenciaTransaccion { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty; // "APROBADA" | "RECHAZADA" | "PENDIENTE"
    public string? Firma { get; set; } // firma HMAC simulada para verificar autenticidad del webhook
}
