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

    /// <summary>Precio de lista completo del servicio, antes de aplicar cobertura de aseguradora.</summary>
    public decimal PrecioServicio { get; set; }

    /// <summary>Null si el paciente es particular (sin aseguradora activa).</summary>
    public Guid? AseguradoraId { get; set; }
    public string? AseguradoraNombre { get; set; }
    public decimal PorcentajeCobertura { get; set; }
    public decimal MontoCubierto { get; set; }

    /// <summary>Lo que paga el paciente antes de IVA/propina (= PrecioServicio - MontoCubierto).</summary>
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
