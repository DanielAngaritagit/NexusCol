using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NexusCol.Application.Common;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

/// <summary>
/// Simula el flujo de checkout de una pasarela colombiana (Epayco/Wompi): crea el pago en Pendiente,
/// y luego un webhook (ver ProcesarWebhookAsync) lo mueve a Aprobado/Rechazado, tal como ocurriría en producción.
/// </summary>
public class PagoService(ApplicationDbContext db, IConfiguration configuration) : IPagoService
{
    // Simula la "llave secreta" que Epayco/Wompi te dan para firmar/verificar webhooks (HMAC).
    // Se lee de configuración (Pagos:SecretoWebhookSandbox / variable de entorno) en vez de quedar
    // fija en el código fuente, con un valor por defecto solo para que el sandbox funcione sin
    // configuración adicional en desarrollo. En un flujo real con dinero de verdad, la pasarela
    // jamás expondría esta llave al navegador; aquí sí se expone a propósito (ver PagosController)
    // porque el simulador necesita poder "actuar" como la pasarela.
    private string SecretoCompartidoSimulado => configuration["Pagos:SecretoWebhookSandbox"] is { Length: > 0 } valor
        ? valor
        : "nexuscol-sandbox-secret-2026";

    public string CalcularFirma(string referenciaTransaccion, string estado)
    {
        var clave = Encoding.UTF8.GetBytes(SecretoCompartidoSimulado);
        var mensaje = Encoding.UTF8.GetBytes($"{referenciaTransaccion}|{estado.ToUpperInvariant()}");
        return Convert.ToHexString(HMACSHA256.HashData(clave, mensaje));
    }

    public async Task<Result<CheckoutResumenDto>> CalcularResumenAsync(Guid tenantId, Guid reservaId, decimal propinaMonto, CancellationToken ct = default)
    {
        var reserva = await db.Reservas
            .Include(r => r.Servicio)
            .SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);

        if (reserva is null)
            return Result<CheckoutResumenDto>.Fallo("La reserva no existe.");

        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);

        if (propinaMonto < 0)
            return Result<CheckoutResumenDto>.Fallo("La propina no puede ser negativa.");

        if (!tenant.PermitePropina && propinaMonto > 0)
            return Result<CheckoutResumenDto>.Fallo("Este negocio no acepta propina opcional.");

        var precioServicio = reserva.Servicio.Precio;

        var (aseguradora, montoCubierto) = await CalcularCoberturaAsync(tenantId, reserva.ClienteId, precioServicio, ct);
        var subtotalPaciente = precioServicio - montoCubierto;

        var ivaPorcentaje = reserva.Servicio.IvaPorcentaje ?? tenant.IvaPorcentajeDefecto;
        // El IVA (cuando aplica) se calcula sobre lo que efectivamente paga el paciente, no sobre el precio
        // de lista completo — lo que cubre la aseguradora no es un ingreso gravable para este checkout simulado.
        var ivaMonto = Math.Round(subtotalPaciente * ivaPorcentaje / 100m, 2);
        var total = subtotalPaciente + ivaMonto + propinaMonto;

        return Result<CheckoutResumenDto>.Exito(new CheckoutResumenDto
        {
            ReservaId = reservaId,
            PrecioServicio = precioServicio,
            AseguradoraId = aseguradora?.Id,
            AseguradoraNombre = aseguradora?.Nombre,
            PorcentajeCobertura = aseguradora?.PorcentajeCobertura ?? 0,
            MontoCubierto = montoCubierto,
            Subtotal = subtotalPaciente,
            IvaMonto = ivaMonto,
            PropinaMonto = propinaMonto,
            Total = total
        });
    }

    /// <summary>
    /// Si el paciente tiene una aseguradora activa asignada, calcula cuánto "cubre" (simulado: no hay
    /// autorización real ni integración con la EPS, solo el ajuste de precio en el checkout).
    /// </summary>
    private async Task<(Aseguradora? aseguradora, decimal montoCubierto)> CalcularCoberturaAsync(Guid tenantId, Guid clienteId, decimal precioServicio, CancellationToken ct)
    {
        var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == clienteId, ct);
        if (paciente?.AseguradoraId is not { } aseguradoraId) return (null, 0);

        var aseguradora = await db.Aseguradoras.SingleOrDefaultAsync(a => a.Id == aseguradoraId && a.TenantId == tenantId && a.Activa, ct);
        if (aseguradora is null) return (null, 0);

        var montoCubierto = Math.Round(precioServicio * aseguradora.PorcentajeCobertura / 100m, 2);
        return (aseguradora, montoCubierto);
    }

    public async Task<Result<Guid>> IniciarCheckoutAsync(Guid tenantId, Guid clienteId, CheckoutRequest request, string direccionIp, string? userAgent, CancellationToken ct = default)
    {
        if (!request.AceptaHabeasData)
            return Result<Guid>.Fallo("Debes aceptar el tratamiento de datos personales (Habeas Data) para continuar.");

        var resumen = await CalcularResumenAsync(tenantId, request.ReservaId, request.PropinaMonto, ct);
        if (!resumen.EsExitoso)
            return Result<Guid>.Fallo(resumen.Errores);

        var reservaYaTienePago = await db.Pagos.AnyAsync(p => p.ReservaId == request.ReservaId, ct);
        if (reservaYaTienePago)
            return Result<Guid>.Fallo("Esta reserva ya tiene un pago asociado.");

        // Registro de auditoría del consentimiento Habeas Data (Ley 1581 de 2012), independiente del resultado del pago.
        db.ConsentimientosAuditoria.Add(new ConsentimientoAuditoria
        {
            TenantId = tenantId,
            UsuarioId = clienteId,
            Aceptado = request.AceptaHabeasData,
            DireccionIp = direccionIp,
            UserAgent = userAgent
        });

        var pago = new Pago
        {
            TenantId = tenantId,
            ReservaId = request.ReservaId,
            Pasarela = request.Pasarela,
            MetodoPago = request.MetodoPago,
            Subtotal = resumen.Valor!.Subtotal,
            IvaMonto = resumen.Valor.IvaMonto,
            PropinaMonto = resumen.Valor.PropinaMonto,
            Total = resumen.Valor.Total,
            AseguradoraId = resumen.Valor.AseguradoraId,
            AseguradoraNombre = resumen.Valor.AseguradoraNombre,
            PorcentajeCubierto = resumen.Valor.PorcentajeCobertura,
            MontoCubierto = resumen.Valor.MontoCubierto,
            Estado = EstadoPago.Pendiente,
            ReferenciaTransaccion = $"{request.Pasarela.ToString().ToUpperInvariant()}-{Guid.NewGuid():N}"[..30]
        };

        db.Pagos.Add(pago);
        await db.SaveChangesAsync(ct);

        return Result<Guid>.Exito(pago.Id);
    }

    public async Task<Result> ProcesarWebhookAsync(WebhookPasarelaPayload payload, CancellationToken ct = default)
    {
        var pago = await db.Pagos
            .IgnoreQueryFilters()
            .Include(p => p.Reserva)
            .SingleOrDefaultAsync(p => p.ReferenciaTransaccion == payload.ReferenciaTransaccion, ct);

        if (pago is null)
            return Result.Fallo("Referencia de transacción no encontrada.");

        var firmaEsperada = CalcularFirma(payload.ReferenciaTransaccion, payload.Estado);

        // Comparación en tiempo constante: evita que un atacante infiera la firma válida
        // midiendo cuánto tarda la respuesta según hasta qué carácter coincide.
        var firmaEsperadaBytes = Encoding.UTF8.GetBytes(firmaEsperada);
        var firmaRecibidaBytes = Encoding.UTF8.GetBytes((payload.Firma ?? string.Empty).ToUpperInvariant());
        var firmaValida = firmaEsperadaBytes.Length == firmaRecibidaBytes.Length
            && CryptographicOperations.FixedTimeEquals(firmaEsperadaBytes, firmaRecibidaBytes);

        if (!firmaValida)
            return Result.Fallo("La firma del webhook no es válida. Notificación descartada por seguridad.");

        pago.PayloadWebhook = System.Text.Json.JsonSerializer.Serialize(payload);

        pago.Estado = payload.Estado.ToUpperInvariant() switch
        {
            "APROBADA" => EstadoPago.Aprobado,
            "RECHAZADA" => EstadoPago.Rechazado,
            _ => EstadoPago.Pendiente
        };

        if (pago.Estado == EstadoPago.Aprobado)
        {
            pago.FechaConfirmacionUtc = DateTime.UtcNow;
            pago.Reserva.Estado = EstadoReserva.Confirmada;
        }

        await db.SaveChangesAsync(ct);
        return Result.Exito();
    }
}
