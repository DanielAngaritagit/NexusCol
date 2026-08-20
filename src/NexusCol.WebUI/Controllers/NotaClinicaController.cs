using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;

namespace NexusCol.WebUI.Controllers;

[Authorize]
public class NotaClinicaController(INotaClinicaService notaClinicaService, IReservaService reservaService, ITenantProvider tenantProvider) : Controller
{
    private Guid TenantId => tenantProvider.TenantIdActual
        ?? throw new InvalidOperationException("No se pudo resolver el negocio (tenant) de la petición.");

    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private bool EsStaff => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Operador);

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> Editar(Guid reservaId)
    {
        var reserva = await reservaService.ObtenerDetalleAsync(TenantId, reservaId);
        if (reserva is null) return NotFound();

        var notaExistente = await notaClinicaService.ObtenerPorReservaAsync(TenantId, reservaId);

        ViewBag.Reserva = reserva;
        return View(notaExistente ?? new NotaClinicaDto { ReservaId = reservaId });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(Guid reservaId, GuardarNotaClinicaRequest request)
    {
        var resultado = await notaClinicaService.GuardarAsync(TenantId, reservaId, UsuarioId, request);

        TempData[resultado.EsExitoso ? "Mensaje" : "Error"] = resultado.EsExitoso
            ? "Nota clínica guardada."
            : string.Join(" ", resultado.Errores);

        return RedirectToAction("Detalle", "Reservas", new { id = reservaId });
    }

    /// <summary>Historial completo de un paciente: el personal puede ver el de cualquier paciente de su tenant; el paciente, solo el propio.</summary>
    [HttpGet]
    public async Task<IActionResult> Historial(Guid pacienteId)
    {
        if (!EsStaff && pacienteId != UsuarioId)
            return Forbid();

        var historial = await notaClinicaService.ObtenerHistorialPacienteAsync(TenantId, pacienteId);

        ViewBag.PacienteId = pacienteId;
        ViewBag.EsPropio = pacienteId == UsuarioId;
        return View(historial);
    }
}
