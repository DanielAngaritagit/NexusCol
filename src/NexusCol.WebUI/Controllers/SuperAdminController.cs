using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.Validation;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Models;

namespace NexusCol.WebUI.Controllers;

/// <summary>
/// Panel de la plataforma NexusCol (no de un negocio puntual): da de alta nuevos tenants. Sin esto, el sistema
/// sería "multi-tenant" solo en la arquitectura, porque no habría forma de sumar un negocio sin editar la BD a mano.
/// </summary>
[Authorize(Roles = AppRoles.SuperAdmin)]
public class SuperAdminController(ApplicationDbContext db, UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Tenants()
    {
        var tenants = await db.Tenants.OrderBy(t => t.Nombre).ToListAsync();
        return View(tenants);
    }

    [HttpGet]
    public IActionResult CrearTenant() => View(new CrearTenantViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearTenant(CrearTenantViewModel model)
    {
        if (!ColombianIdValidator.EsValido(TipoDocumento.NIT, model.Nit))
            ModelState.AddModelError(nameof(model.Nit), "El NIT no es válido (verifica el dígito de verificación).");

        if (!ColombianIdValidator.EsValido(model.AdminTipoDocumento, model.AdminNumeroDocumento))
            ModelState.AddModelError(nameof(model.AdminNumeroDocumento), "El número de documento no es válido para el tipo seleccionado.");

        if (await db.Tenants.AnyAsync(t => t.Slug == model.Slug))
            ModelState.AddModelError(nameof(model.Slug), "Ese identificador de URL ya está en uso por otro negocio.");

        if (await db.Tenants.AnyAsync(t => t.Nit == model.Nit))
            ModelState.AddModelError(nameof(model.Nit), "Ya existe un negocio registrado con ese NIT.");

        if (!ModelState.IsValid) return View(model);

        var tenant = new Tenant
        {
            Nombre = model.Nombre,
            Nit = model.Nit,
            Slug = model.Slug,
            EmailContacto = model.EmailContacto,
            TelefonoContacto = model.TelefonoContacto,
            ColorPrimarioHex = model.ColorPrimarioHex,
            Activo = true
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var admin = new ApplicationUser
        {
            UserName = model.AdminEmail,
            Email = model.AdminEmail,
            EmailConfirmed = true,
            NombreCompleto = model.AdminNombreCompleto,
            TipoDocumento = model.AdminTipoDocumento,
            NumeroDocumento = model.AdminNumeroDocumento,
            TenantId = tenant.Id,
            AceptoHabeasData = true,
            FechaAceptacionHabeasData = DateTime.UtcNow
        };

        var resultado = await userManager.CreateAsync(admin, model.AdminPassword);
        if (!resultado.Succeeded)
        {
            // El tenant ya se guardó; si falla la cuenta de admin, no lo deshacemos: queda disponible
            // para reintentar la creación del administrador (evita perder el NIT/slug ya validados).
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            TempData["Error"] = "El negocio se creó, pero falló la cuenta de administrador: " + string.Join(" ", resultado.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Tenants));
        }

        await userManager.AddToRoleAsync(admin, AppRoles.Admin);

        TempData["Mensaje"] = $"Negocio \"{tenant.Nombre}\" creado. Compartile a {model.AdminEmail} la contraseña temporal para que inicie sesión.";
        return RedirectToAction(nameof(Tenants));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleTenantActivo(Guid id)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(t => t.Id == id);
        if (tenant is null) return NotFound();

        tenant.Activo = !tenant.Activo;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Tenants));
    }
}
