using NexusCol.Application.Common;
using NexusCol.Application.DTOs;

namespace NexusCol.Application.Interfaces;

public interface IPagoService
{
    Task<Result<CheckoutResumenDto>> CalcularResumenAsync(Guid tenantId, Guid reservaId, decimal propinaMonto, CancellationToken ct = default);

    /// <summary>Crea el registro de Pago en estado Pendiente y simula el redireccionamiento a la pasarela (Epayco/Wompi).</summary>
    Task<Result<Guid>> IniciarCheckoutAsync(Guid tenantId, Guid clienteId, CheckoutRequest request, string direccionIp, string? userAgent, CancellationToken ct = default);

    /// <summary>
    /// Procesa la notificación (webhook) simulada de la pasarela y actualiza el estado del pago/reserva.
    /// No recibe tenantId: igual que un webhook real de Epayco/Wompi, identifica el pago únicamente por la
    /// referencia de transacción (única globalmente), ignorando el filtro multi-tenant de la petición.
    /// </summary>
    Task<Result> ProcesarWebhookAsync(WebhookPasarelaPayload payload, CancellationToken ct = default);

    /// <summary>Calcula la firma HMAC simulada de un webhook de pasarela, para el simulador de sandbox.</summary>
    string CalcularFirma(string referenciaTransaccion, string estado);
}
