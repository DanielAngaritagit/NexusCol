using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Application.Validation;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Models;

namespace NexusCol.WebUI.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
public class AdminController(
    IReporteService reporteService,
    ITenantProvider tenantProvider,
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : Controller
{
    private Guid TenantId => tenantProvider.TenantIdActual
        ?? throw new InvalidOperationException("No se pudo resolver el negocio (tenant) de la petición.");

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var metricas = await reporteService.ObtenerMetricasAsync(TenantId);
        return View(metricas);
    }

    [HttpGet]
    public async Task<IActionResult> Servicios()
    {
        var servicios = await db.Servicios.Where(s => s.TenantId == TenantId).OrderBy(s => s.Nombre).ToListAsync();
        return View(servicios);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public IActionResult CrearServicio() => View(new CrearServicioRequest());

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearServicio(CrearServicioRequest request)
    {
        if (!ModelState.IsValid) return View(request);

        db.Servicios.Add(new ServicioReservable
        {
            TenantId = TenantId,
            Nombre = request.Nombre,
            Descripcion = request.Descripcion,
            DuracionMinutos = request.DuracionMinutos,
            Precio = request.Precio,
            IvaPorcentaje = request.IvaPorcentaje,
            Activo = true
        });
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Servicio creado correctamente.";
        return RedirectToAction(nameof(Servicios));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditarServicio(Guid id)
    {
        var servicio = await db.Servicios.SingleOrDefaultAsync(s => s.Id == id && s.TenantId == TenantId);
        if (servicio is null) return NotFound();

        return View(new EditarServicioRequest
        {
            Id = servicio.Id,
            Nombre = servicio.Nombre,
            Descripcion = servicio.Descripcion,
            DuracionMinutos = servicio.DuracionMinutos,
            Precio = servicio.Precio,
            IvaPorcentaje = servicio.IvaPorcentaje,
            Activo = servicio.Activo
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarServicio(EditarServicioRequest request)
    {
        if (!ModelState.IsValid) return View(request);

        var servicio = await db.Servicios.SingleOrDefaultAsync(s => s.Id == request.Id && s.TenantId == TenantId);
        if (servicio is null) return NotFound();

        servicio.Nombre = request.Nombre;
        servicio.Descripcion = request.Descripcion;
        servicio.DuracionMinutos = request.DuracionMinutos;
        servicio.Precio = request.Precio;
        servicio.IvaPorcentaje = request.IvaPorcentaje;
        servicio.Activo = request.Activo;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Servicio actualizado correctamente.";
        return RedirectToAction(nameof(Servicios));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleServicio(Guid id)
    {
        var servicio = await db.Servicios.SingleOrDefaultAsync(s => s.Id == id && s.TenantId == TenantId);
        if (servicio is null) return NotFound();

        servicio.Activo = !servicio.Activo;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Servicios));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Configuracion()
    {
        var tenant = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        return View(new ConfiguracionNegocioViewModel
        {
            HoraAperturaLocal = tenant.HoraAperturaLocal,
            HoraCierreLocal = tenant.HoraCierreLocal,
            DiasLaborales = tenant.DiasLaborales.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList(),
            IvaPorcentajeDefecto = tenant.IvaPorcentajeDefecto,
            PermitePropina = tenant.PermitePropina,
            PermiteAutoagendamiento = tenant.PermiteAutoagendamiento,
            Slug = tenant.Slug,
            ColorPrimarioHex = tenant.ColorPrimarioHex
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Configuracion(ConfiguracionNegocioViewModel model)
    {
        if (model.HoraCierreLocal <= model.HoraAperturaLocal)
            ModelState.AddModelError(nameof(model.HoraCierreLocal), "La hora de cierre debe ser posterior a la de apertura.");

        if (model.DiasLaborales.Count == 0)
            ModelState.AddModelError(nameof(model.DiasLaborales), "Elige al menos un día laboral.");

        if (!ModelState.IsValid)
        {
            model.Slug = await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.Slug).SingleAsync();
            return View(model);
        }

        var tenant = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        tenant.HoraAperturaLocal = model.HoraAperturaLocal;
        tenant.HoraCierreLocal = model.HoraCierreLocal;
        tenant.DiasLaborales = string.Join(',', model.DiasLaborales.Order());
        tenant.IvaPorcentajeDefecto = model.IvaPorcentajeDefecto;
        tenant.PermitePropina = model.PermitePropina;
        tenant.PermiteAutoagendamiento = model.PermiteAutoagendamiento;
        tenant.ColorPrimarioHex = model.ColorPrimarioHex;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Configuración del negocio actualizada.";
        return RedirectToAction(nameof(Configuracion));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Operadores()
    {
        var operadorRoleId = await db.Roles.Where(r => r.Name == AppRoles.Operador).Select(r => r.Id).SingleOrDefaultAsync();
        var operadores = operadorRoleId == Guid.Empty
            ? []
            : await db.Users
                .Where(u => u.TenantId == TenantId && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == operadorRoleId))
                .OrderBy(u => u.NombreCompleto)
                .ToListAsync();

        return View(operadores);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public IActionResult CrearOperador() => View(new CrearOperadorViewModel());

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearOperador(CrearOperadorViewModel model)
    {
        if (!ColombianIdValidator.EsValido(model.TipoDocumento, model.NumeroDocumento))
            ModelState.AddModelError(nameof(model.NumeroDocumento), "El número de documento no es válido para el tipo seleccionado.");

        if (!ModelState.IsValid) return View(model);

        var operador = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            NombreCompleto = model.NombreCompleto,
            TipoDocumento = model.TipoDocumento,
            NumeroDocumento = model.NumeroDocumento,
            PhoneNumber = model.Telefono,
            TenantId = TenantId,
            AceptoHabeasData = true,
            FechaAceptacionHabeasData = DateTime.UtcNow
        };

        var resultado = await userManager.CreateAsync(operador, model.Password);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await userManager.AddToRoleAsync(operador, AppRoles.Operador);

        TempData["Mensaje"] = $"Se creó la cuenta de {model.NombreCompleto}. Compartile el correo y la contraseña temporal para que inicie sesión.";
        return RedirectToAction(nameof(Operadores));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleOperadorActivo(Guid id)
    {
        var operador = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.TenantId == TenantId);
        if (operador is null) return NotFound();

        operador.Activo = !operador.Activo;
        operador.LockoutEnd = operador.Activo ? null : DateTimeOffset.MaxValue;
        operador.LockoutEnabled = true;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Operadores));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Aseguradoras()
    {
        var aseguradoras = await db.Aseguradoras.Where(a => a.TenantId == TenantId).OrderBy(a => a.Nombre).ToListAsync();
        return View(aseguradoras);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public IActionResult CrearAseguradora() => View(new CrearAseguradoraRequest());

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearAseguradora(CrearAseguradoraRequest request)
    {
        if (!ModelState.IsValid) return View(request);

        var nitDuplicado = await db.Aseguradoras.AnyAsync(a => a.TenantId == TenantId && a.Nit == request.Nit);
        if (nitDuplicado)
        {
            ModelState.AddModelError(nameof(request.Nit), "Ya existe una aseguradora con ese NIT.");
            return View(request);
        }

        db.Aseguradoras.Add(new Aseguradora
        {
            TenantId = TenantId,
            Nombre = request.Nombre,
            Nit = request.Nit,
            PorcentajeCobertura = request.PorcentajeCobertura,
            Activa = true
        });
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Aseguradora agregada correctamente.";
        return RedirectToAction(nameof(Aseguradoras));
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditarAseguradora(Guid id)
    {
        var aseguradora = await db.Aseguradoras.SingleOrDefaultAsync(a => a.Id == id && a.TenantId == TenantId);
        if (aseguradora is null) return NotFound();

        return View(new EditarAseguradoraRequest
        {
            Id = aseguradora.Id,
            Nombre = aseguradora.Nombre,
            Nit = aseguradora.Nit,
            PorcentajeCobertura = aseguradora.PorcentajeCobertura,
            Activa = aseguradora.Activa
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarAseguradora(EditarAseguradoraRequest request)
    {
        if (!ModelState.IsValid) return View(request);

        var aseguradora = await db.Aseguradoras.SingleOrDefaultAsync(a => a.Id == request.Id && a.TenantId == TenantId);
        if (aseguradora is null) return NotFound();

        var nitDuplicado = await db.Aseguradoras.AnyAsync(a => a.TenantId == TenantId && a.Nit == request.Nit && a.Id != request.Id);
        if (nitDuplicado)
        {
            ModelState.AddModelError(nameof(request.Nit), "Ya existe otra aseguradora con ese NIT.");
            return View(request);
        }

        aseguradora.Nombre = request.Nombre;
        aseguradora.Nit = request.Nit;
        aseguradora.PorcentajeCobertura = request.PorcentajeCobertura;
        aseguradora.Activa = request.Activa;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Aseguradora actualizada correctamente.";
        return RedirectToAction(nameof(Aseguradoras));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAseguradora(Guid id)
    {
        var aseguradora = await db.Aseguradoras.SingleOrDefaultAsync(a => a.Id == id && a.TenantId == TenantId);
        if (aseguradora is null) return NotFound();

        aseguradora.Activa = !aseguradora.Activa;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Aseguradoras));
    }

    [HttpGet]
    public IActionResult Reportes()
    {
        var filtro = new ReporteFiltroDto
        {
            FechaDesde = DateOnly.FromDateTime(DateTime.Today.AddDays(-30)),
            FechaHasta = DateOnly.FromDateTime(DateTime.Today)
        };
        return View(filtro);
    }

    [HttpGet]
    public async Task<IActionResult> ExportarPdf(DateOnly fechaDesde, DateOnly fechaHasta)
    {
        var pdf = await reporteService.GenerarReservasPdfAsync(TenantId, new ReporteFiltroDto { FechaDesde = fechaDesde, FechaHasta = fechaHasta });
        return File(pdf, "application/pdf", $"reservas_{fechaDesde:yyyyMMdd}_{fechaHasta:yyyyMMdd}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarExcel(DateOnly fechaDesde, DateOnly fechaHasta)
    {
        var excel = await reporteService.GenerarReservasExcelAsync(TenantId, new ReporteFiltroDto { FechaDesde = fechaDesde, FechaHasta = fechaHasta });
        return File(excel, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reservas_{fechaDesde:yyyyMMdd}_{fechaHasta:yyyyMMdd}.xlsx");
    }
}
