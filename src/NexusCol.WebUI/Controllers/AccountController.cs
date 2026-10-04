using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.Validation;
using NexusCol.Domain.Common;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;
using NexusCol.WebUI.Models;

namespace NexusCol.WebUI.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext db,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var resultado = await signInManager.PasswordSignInAsync(model.Email, model.Password, model.RecordarSesion, lockoutOnFailure: true);

        if (resultado.Succeeded)
        {
            logger.LogInformation("Usuario {Email} inició sesión.", model.Email);
            return RedirectDespuesDeLogin(model.ReturnUrl);
        }

        if (resultado.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tu cuenta fue bloqueada temporalmente por varios intentos fallidos. Intenta de nuevo más tarde.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Registro(string? tenant = null, string? returnUrl = null)
    {
        return View(new RegistroViewModel { TenantSlug = tenant ?? string.Empty, ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registro(RegistroViewModel model)
    {
        if (!ColombianIdValidator.EsValido(model.TipoDocumento, model.NumeroDocumento))
        {
            ModelState.AddModelError(nameof(model.NumeroDocumento), "El número de documento no es válido para el tipo seleccionado.");
        }

        var tenant = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == model.TenantSlug);
        if (tenant is null)
        {
            ModelState.AddModelError(string.Empty, "El negocio al que intentas registrarte no existe.");
        }

        if (!ModelState.IsValid) return View(model);

        var usuario = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            NombreCompleto = model.NombreCompleto,
            TipoDocumento = model.TipoDocumento,
            NumeroDocumento = model.NumeroDocumento,
            PhoneNumber = model.Telefono,
            TenantId = tenant!.Id,
            AceptoHabeasData = model.AceptaHabeasData,
            FechaAceptacionHabeasData = DateTime.UtcNow
        };

        var resultado = await userManager.CreateAsync(usuario, model.Password);

        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await userManager.AddToRoleAsync(usuario, AppRoles.Cliente);

        db.ConsentimientosAuditoria.Add(new NexusCol.Domain.Entities.ConsentimientoAuditoria
        {
            TenantId = tenant.Id,
            UsuarioId = usuario.Id,
            Aceptado = model.AceptaHabeasData,
            DireccionIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            UserAgent = Request.Headers.UserAgent.ToString()
        });
        await db.SaveChangesAsync();

        await signInManager.SignInAsync(usuario, isPersistent: false);
        logger.LogInformation("Nuevo cliente registrado: {Email} en tenant {TenantId}.", model.Email, tenant.Id);

        return RedirectDespuesDeLogin(model.ReturnUrl);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    /// <summary>
    /// No hay servidor de correo configurado en este proyecto, así que en vez de enviar un email (que requeriría
    /// credenciales SMTP que no tenemos), el enlace de recuperación se muestra directamente en la página de
    /// confirmación — igual que el "sandbox" de pagos, es una simulación explícita, no un envío real.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var usuario = await userManager.FindByEmailAsync(model.Email);
        if (usuario is null)
        {
            // No revelamos si el correo existe o no (evita enumeración de cuentas).
            return RedirectToAction(nameof(ForgotPasswordConfirmation));
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(usuario);
        var enlace = Url.Action(nameof(ResetPassword), "Account", new { email = model.Email, token }, Request.Scheme);

        logger.LogInformation("Enlace de recuperación generado para {Email}: {Enlace}", model.Email, enlace);
        TempData["EnlaceRecuperacion"] = enlace;

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string email, string token)
    {
        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var usuario = await userManager.FindByEmailAsync(model.Email);
        if (usuario is null)
        {
            // Mismo mensaje genérico que en el flujo exitoso, para no revelar si la cuenta existe.
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        var resultado = await userManager.ResetPasswordAsync(usuario, model.Token, model.Password);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        logger.LogInformation("Contraseña restablecida para {Email}.", model.Email);
        return RedirectToAction(nameof(ResetPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPasswordConfirmation() => View();

    /// <summary>Manda al usuario a la pantalla de Google/Microsoft; al volver cae en LoginExternoRetorno.</summary>
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginExterno(string proveedor, string? returnUrl = null)
    {
        var esquemas = await signInManager.GetExternalAuthenticationSchemesAsync();
        if (!esquemas.Any(e => e.Name == proveedor))
            return RedirectToAction(nameof(Login), new { returnUrl });

        var urlRetorno = Url.Action(nameof(LoginExternoRetorno), new { returnUrl });
        var propiedades = signInManager.ConfigureExternalAuthenticationProperties(proveedor, urlRetorno);
        return Challenge(propiedades, proveedor);
    }

    /// <summary>
    /// Solo da acceso a cuentas que ya existen: el registro exige tenant, documento validado y aceptación de
    /// Habeas Data, cosas que Google/Microsoft no entregan. La primera vez vincula el proveedor a la cuenta
    /// con el mismo correo — seguro porque ambos entregan solo correos verificados (Microsoft limitado a
    /// cuentas personales, ver Program.cs).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> LoginExternoRetorno(string? returnUrl = null, string? remoteError = null)
    {
        var info = remoteError is null ? await signInManager.GetExternalLoginInfoAsync() : null;
        if (info is null)
            return ErrorLoginExterno("No pudimos iniciar sesión con ese proveedor. Intenta de nuevo.", returnUrl);

        var resultado = await signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (resultado.Succeeded)
        {
            logger.LogInformation("Usuario inició sesión con {Proveedor}.", info.LoginProvider);
            return RedirectDespuesDeLogin(returnUrl);
        }
        if (resultado.IsLockedOut)
            return ErrorLoginExterno("Tu cuenta fue bloqueada temporalmente por varios intentos fallidos. Intenta de nuevo más tarde.", returnUrl);

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var usuario = string.IsNullOrEmpty(email) ? null : await userManager.FindByEmailAsync(email);
        if (usuario is null)
            return ErrorLoginExterno($"No hay una cuenta de NexusCol con el correo de tu cuenta de {info.ProviderDisplayName}. Regístrate primero o pide acceso a tu institución.", returnUrl);
        if (await userManager.IsLockedOutAsync(usuario))
            return ErrorLoginExterno("Tu cuenta fue bloqueada temporalmente por varios intentos fallidos. Intenta de nuevo más tarde.", returnUrl);

        var vinculado = await userManager.AddLoginAsync(usuario, info);
        if (!vinculado.Succeeded)
            return ErrorLoginExterno("No pudimos vincular tu cuenta. Intenta de nuevo.", returnUrl);

        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await signInManager.SignInAsync(usuario, isPersistent: false, info.LoginProvider);
        logger.LogInformation("Usuario {Email} vinculó e inició sesión con {Proveedor}.", email, info.LoginProvider);
        return RedirectDespuesDeLogin(returnUrl);
    }

    private ViewResult ErrorLoginExterno(string mensaje, string? returnUrl)
    {
        ModelState.AddModelError(string.Empty, mensaje);
        return View(nameof(Login), new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectDespuesDeLogin(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        if (User.IsInRole(AppRoles.SuperAdmin))
            return RedirectToAction("Tenants", "SuperAdmin");

        if (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Operador))
            return RedirectToAction("Dashboard", "Admin");

        return RedirectToAction("MisReservas", "Reservas");
    }
}
