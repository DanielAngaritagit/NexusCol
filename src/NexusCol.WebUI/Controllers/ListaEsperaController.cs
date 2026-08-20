using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Infrastructure.Identity;

namespace NexusCol.WebUI.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
public class ListaEsperaController(IListaEsperaService listaEsperaService, ITenantProvider tenantProvider) : Controller
{
    private Guid TenantId => tenantProvider.TenantIdActual
        ?? throw new InvalidOperationException("No se pudo resolver el negocio (tenant) de la petición.");

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var entradas = await listaEsperaService.ObtenerActivasAsync(TenantId);
        return View(entradas);
    }

    /// <summary>Se llama desde Reservas/Agendar cuando no hay horarios disponibles para el servicio elegido.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Agregar(Guid pacienteId, Guid servicioId, DateOnly? fechaDeseada, string? notas)
    {
        var resultado = await listaEsperaService.AgregarAsync(TenantId, new AgregarAListaEsperaRequest
        {
            ClienteId = pacienteId,
            ServicioId = servicioId,
            FechaDeseada = fechaDeseada,
            Notas = notas
        });

        if (!resultado.EsExitoso)
            return BadRequest(new { error = string.Join(" ", resultado.Errores) });

        return Json(new { id = resultado.Valor });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(Guid id)
    {
        var resultado = await listaEsperaService.CancelarAsync(TenantId, id);
        TempData[resultado.EsExitoso ? "Mensaje" : "Error"] = resultado.EsExitoso
            ? "Se sacó al paciente de la lista de espera."
            : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Index));
    }
}
