using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;
using NexusCol.Infrastructure.Services;

namespace NexusCol.WebUI.Controllers;

public class PagosController(
    IPagoService pagoService,
    ITenantProvider tenantProvider,
    ApplicationDbContext db) : Controller
{
    private Guid TenantId => tenantProvider.TenantIdActual
        ?? throw new InvalidOperationException("No se pudo resolver el negocio (tenant) de la petición.");

    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [Authorize(Roles = AppRoles.Cliente)]
    public async Task<IActionResult> Checkout(Guid reservaId)
    {
        var reserva = await db.Reservas.Include(r => r.Servicio)
            .SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == TenantId && r.ClienteId == UsuarioId);
        if (reserva is null) return NotFound();

        var tenant = await db.Tenants.SingleAsync(t => t.Id == TenantId);

        var resumen = await pagoService.CalcularResumenAsync(TenantId, reservaId, 0);
        if (!resumen.EsExitoso)
        {
            TempData["Error"] = string.Join(" ", resumen.Errores);
            return RedirectToAction("MisReservas", "Reservas");
        }

        ViewBag.Tenant = tenant;
        ViewBag.Reserva = reserva;
        return View(resumen.Valor);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Cliente)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IniciarCheckout(CheckoutRequest request)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
        var userAgent = Request.Headers.UserAgent.ToString();

        var resultado = await pagoService.IniciarCheckoutAsync(TenantId, UsuarioId, request, ip, userAgent);
        if (!resultado.EsExitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
            return RedirectToAction(nameof(Checkout), new { reservaId = request.ReservaId });
        }

        return RedirectToAction(nameof(Procesando), new { pagoId = resultado.Valor });
    }

    /// <summary>
    /// Pantalla "sandbox": simula la ventana de la pasarela (Epayco/Wompi) donde el usuario de prueba elige
    /// si la transacción se aprueba o se rechaza. En producción esto lo decide el banco/la pasarela, no la app.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = AppRoles.Cliente)]
    public async Task<IActionResult> Procesando(Guid pagoId)
    {
        var pago = await db.Pagos.Include(p => p.Reserva)
            .SingleOrDefaultAsync(p => p.Id == pagoId && p.TenantId == TenantId);
        if (pago is null) return NotFound();

        ViewBag.FirmaAprobada = PagoService.CalcularFirma(pago.ReferenciaTransaccion, "APROBADA");
        ViewBag.FirmaRechazada = PagoService.CalcularFirma(pago.ReferenciaTransaccion, "RECHAZADA");
        return View(pago);
    }

    /// <summary>Endpoint real de webhook: lo llamaría Epayco/Wompi (o, en este sandbox, el botón simulador). Anónimo por diseño.</summary>
    [HttpPost]
    [AllowAnonymous]
    [Route("api/webhooks/pagos")]
    public async Task<IActionResult> Webhook([FromBody] WebhookPasarelaPayload payload)
    {
        var resultado = await pagoService.ProcesarWebhookAsync(payload);
        return resultado.EsExitoso ? Ok(new { procesado = true }) : BadRequest(new { errores = resultado.Errores });
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Cliente)]
    public async Task<IActionResult> Confirmacion(Guid pagoId)
    {
        var pago = await db.Pagos.Include(p => p.Reserva).ThenInclude(r => r.Servicio)
            .SingleOrDefaultAsync(p => p.Id == pagoId && p.TenantId == TenantId);
        if (pago is null) return NotFound();

        return View(pago);
    }
}
