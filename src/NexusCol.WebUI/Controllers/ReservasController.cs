using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Application.Validation;
using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.WebUI.Controllers;

/// <summary>
/// El personal (Admin/Operador) agenda siempre. Además, cada institución puede activar el autoagendamiento
/// (Tenant.PermiteAutoagendamiento): el paciente elige servicio, día y hora libre desde la página pública
/// /reservar/{slug}. Con la opción apagada, el paciente solo consulta y paga sus citas (MisReservas/Detalle/Checkout).
/// </summary>
public class ReservasController(
    IReservaService reservaService,
    IAutoagendamientoService autoagendamientoService,
    INotaClinicaService notaClinicaService,
    ITenantProvider tenantProvider,
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : Controller
{
    private Guid TenantId => tenantProvider.TenantIdActual
        ?? throw new InvalidOperationException("No se pudo resolver el negocio (tenant) de la petición.");

    private Guid UsuarioId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Página pública de una institución: /reservar/{tenant} — servicios, contacto y, si la institución lo
    /// activó, el acceso al autoagendamiento.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Publico(string tenant)
    {
        var tenantEntity = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == tenant && t.Activo);
        if (tenantEntity is null) return NotFound();

        var servicios = await db.Servicios
            .Where(s => s.TenantId == tenantEntity.Id && s.Activo)
            .OrderBy(s => s.Nombre)
            .ToListAsync();

        ViewBag.Tenant = tenantEntity;
        return View(servicios);
    }

    // ---------------------------------------------------------------------
    // Autoagendamiento del paciente (solo si la institución lo activó).
    // Las reglas de negocio viven en IAutoagendamientoService; acá solo va lo web: quién mira y a dónde se redirige.
    // ---------------------------------------------------------------------

    /// <summary>
    /// Con sesión iniciada, el tenant de la petición sale del claim de la cuenta, no de la URL (ver TenantProvider):
    /// una cuenta de otra institución no puede ver ni agendar en esta. Se distingue para darle un mensaje claro.
    /// </summary>
    private SesionAutoagenda ClasificarSesion(Guid tenantIdDeLaUrl)
    {
        if (User.Identity?.IsAuthenticated != true) return SesionAutoagenda.Anonimo;
        if (tenantProvider.TenantIdActual != tenantIdDeLaUrl) return SesionAutoagenda.OtraInstitucion;
        return User.IsInRole(AppRoles.Cliente) ? SesionAutoagenda.Paciente : SesionAutoagenda.Personal;
    }

    private static DateOnly HoyEnColombia() => DateOnly.FromDateTime(DateTime.UtcNow.AHoraColombia());

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Autoagendar(string tenant, Guid? servicioId, DateOnly? fecha)
    {
        var tenantEntity = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == tenant && t.Activo);
        if (tenantEntity is null) return NotFound();
        if (!tenantEntity.PermiteAutoagendamiento) return RedirectToAction(nameof(Publico), new { tenant });

        var sesion = ClasificarSesion(tenantEntity.Id);
        var servicios = sesion == SesionAutoagenda.OtraInstitucion
            ? []
            : await db.Servicios
                .Where(s => s.TenantId == tenantEntity.Id && s.Activo)
                .OrderBy(s => s.Nombre)
                .ToListAsync();

        var hoy = HoyEnColombia();
        var maxima = hoy.AddDays(IAutoagendamientoService.DiasMaximosAnticipacion);
        ViewBag.Tenant = tenantEntity;
        ViewBag.Sesion = sesion;
        ViewBag.ServicioIdInicial = servicioId;
        ViewBag.FechaMinima = hoy;
        ViewBag.FechaMaxima = maxima;
        ViewBag.FechaInicial = fecha is { } f && f >= hoy && f <= maxima ? f : await autoagendamientoService.DiaInicialAsync(tenantEntity.Id);
        return View(servicios);
    }

    /// <summary>Horarios libres para el autoagendamiento (AJAX, anónimo: solo expone disponibilidad, nunca datos de pacientes).</summary>
    [HttpGet]
    [AllowAnonymous]
    [EnableRateLimiting("agenda-publica")]
    public async Task<IActionResult> HorariosPublicos(string tenant, Guid servicioId, DateOnly fecha)
    {
        var tenantEntity = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == tenant && t.Activo);
        if (tenantEntity is null || !tenantEntity.PermiteAutoagendamiento) return NotFound();
        if (ClasificarSesion(tenantEntity.Id) == SesionAutoagenda.OtraInstitucion) return Forbid();

        var horarios = await autoagendamientoService.ObtenerHorariosAsync(tenantEntity.Id, servicioId, fecha);
        return Json(horarios.Select(h => new
        {
            epochMs = new DateTimeOffset(DateTime.SpecifyKind(h, DateTimeKind.Utc)).ToUnixTimeMilliseconds(),
            local = h.AHoraColombia().ToString("HH:mm")
        }));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Cliente)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmarAutoagendamiento(string tenant, Guid servicioId, long fechaInicioEpochMs, string? notas)
    {
        var tenantEntity = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == tenant && t.Activo);
        if (tenantEntity is null || !tenantEntity.PermiteAutoagendamiento) return NotFound();
        if (ClasificarSesion(tenantEntity.Id) != SesionAutoagenda.Paciente) return Forbid();

        if (fechaInicioEpochMs < 0 || fechaInicioEpochMs > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
        {
            TempData["Error"] = "El horario elegido no es válido.";
            return RedirectToAction(nameof(Autoagendar), new { tenant, servicioId });
        }

        var fechaInicioUtc = DateTimeOffset.FromUnixTimeMilliseconds(fechaInicioEpochMs).UtcDateTime;
        var resultado = await autoagendamientoService.AgendarAsync(tenantEntity.Id, UsuarioId, servicioId, fechaInicioUtc, notas);

        if (!resultado.EsExitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
            var fechaLocal = DateOnly.FromDateTime(fechaInicioUtc.AHoraColombia());
            return RedirectToAction(nameof(Autoagendar), new { tenant, servicioId, fecha = fechaLocal.ToString("yyyy-MM-dd") });
        }

        TempData["Mensaje"] = "¡Listo! Tu cita quedó agendada. Te enviamos la confirmación por correo.";
        // Ruta "default" explícita: con RedirectToAction se heredaría el {tenant} de /reservar/{tenant}/... y
        // el detalle quedaría en /reservar/{slug}/Detalle/{id} en vez de /Reservas/Detalle/{id}.
        return RedirectToRoute("default", new { controller = "Reservas", action = nameof(Detalle), id = resultado.Valor });
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Cliente)]
    public async Task<IActionResult> MisReservas()
    {
        var reservas = await db.Reservas
            .Include(r => r.Servicio)
            .Include(r => r.Pago)
            .Where(r => r.TenantId == TenantId && r.ClienteId == UsuarioId)
            .OrderByDescending(r => r.FechaInicioUtc)
            .ToListAsync();

        ViewBag.SlugAutoagenda = await db.Tenants
            .Where(t => t.Id == TenantId && t.Activo && t.PermiteAutoagendamiento)
            .Select(t => t.Slug)
            .SingleOrDefaultAsync();

        return View(reservas);
    }

    // ---------------------------------------------------------------------
    // Agendamiento por personal de la entidad de salud (Admin/Operador).
    // ---------------------------------------------------------------------

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> Agendar()
    {
        var servicios = await db.Servicios.Where(s => s.TenantId == TenantId && s.Activo).OrderBy(s => s.Nombre).ToListAsync();
        ViewBag.Aseguradoras = await db.Aseguradoras.Where(a => a.TenantId == TenantId && a.Activa).OrderBy(a => a.Nombre).ToListAsync();
        return View(servicios);
    }

    /// <summary>Búsqueda AJAX de pacientes ya registrados (por nombre, documento o correo), para que el personal los seleccione al agendar.</summary>
    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> BuscarPacientes(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 3) return Json(Array.Empty<PacienteBusquedaDto>());

        var clienteRoleId = await db.Roles.Where(r => r.Name == AppRoles.Cliente).Select(r => r.Id).SingleOrDefaultAsync();
        if (clienteRoleId == Guid.Empty) return Json(Array.Empty<PacienteBusquedaDto>());

        var patron = $"%{query}%";
        var pacientes = await db.Users
            .Where(u => u.TenantId == TenantId && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == clienteRoleId) &&
                        (EF.Functions.ILike(u.NombreCompleto, patron) || EF.Functions.ILike(u.NumeroDocumento, patron) || EF.Functions.ILike(u.Email!, patron)))
            .OrderBy(u => u.NombreCompleto)
            .Take(10)
            .Select(u => new PacienteBusquedaDto(u.Id, u.NombreCompleto, u.NumeroDocumento, u.Email!))
            .ToListAsync();

        return Json(pacientes);
    }

    /// <summary>Registra un paciente nuevo (walk-in o telefónico) para poder agendarle una cita en el acto.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarPaciente(RegistroClienteRequest request)
    {
        if (!ColombianIdValidator.EsValido(request.TipoDocumento, request.NumeroDocumento))
            return BadRequest(new { error = "El número de documento no es válido para el tipo seleccionado." });

        if (string.IsNullOrWhiteSpace(request.NombreCompleto) || string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { error = "Nombre y correo son obligatorios." });

        if (!request.AceptaHabeasData)
            return BadRequest(new { error = "El paciente debe autorizar el tratamiento de sus datos personales." });

        if (request.AseguradoraId is { } aseguradoraId)
        {
            var aseguradoraValida = await db.Aseguradoras.AnyAsync(a => a.Id == aseguradoraId && a.TenantId == TenantId && a.Activa);
            if (!aseguradoraValida)
                return BadRequest(new { error = "La aseguradora seleccionada no es válida." });
        }

        var paciente = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            NombreCompleto = request.NombreCompleto,
            TipoDocumento = request.TipoDocumento,
            NumeroDocumento = request.NumeroDocumento,
            PhoneNumber = request.Telefono,
            TenantId = TenantId,
            AseguradoraId = request.AseguradoraId,
            NumeroAfiliacion = request.NumeroAfiliacion,
            RegimenAfiliacion = request.RegimenAfiliacion,
            AceptoHabeasData = true,
            FechaAceptacionHabeasData = DateTime.UtcNow
        };

        // El paciente no define su propia contraseña acá (lo registra el personal en recepción/teléfono);
        // si más adelante quiere entrar a ver sus citas, usa "¿Olvidaste tu contraseña?" con su correo.
        var resultado = await userManager.CreateAsync(paciente, GenerarPasswordTemporal());
        if (!resultado.Succeeded)
            return BadRequest(new { error = string.Join(" ", resultado.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(paciente, AppRoles.Cliente);

        db.ConsentimientosAuditoria.Add(new NexusCol.Domain.Entities.ConsentimientoAuditoria
        {
            TenantId = TenantId,
            UsuarioId = paciente.Id,
            Aceptado = true,
            DireccionIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            UserAgent = $"Registrado por personal (usuario {UsuarioId}) — {Request.Headers.UserAgent}"
        });
        await db.SaveChangesAsync();

        return Json(new PacienteBusquedaDto(paciente.Id, paciente.NombreCompleto, paciente.NumeroDocumento, paciente.Email!));
    }

    private static string GenerarPasswordTemporal() => $"Temp{Guid.NewGuid():N}".Substring(0, 12) + "#26!";

    /// <summary>Franjas horarias disponibles para un servicio en una fecha (AJAX, usado por el personal al agendar).</summary>
    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> HorariosDisponibles(Guid servicioId, DateOnly fecha, Guid? operadorId = null, Guid? excluirReservaId = null)
    {
        var horarios = await reservaService.ObtenerHorariosDisponiblesAsync(TenantId, servicioId, fecha, operadorId, excluirReservaId);
        return Json(horarios.Select(h => new { utc = h, local = h.AHoraColombia().ToString("HH:mm") }));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearParaPaciente(Guid pacienteId, Guid servicioId, long fechaInicioEpochMs, string? notas)
    {
        var pacienteValido = await db.Users.AnyAsync(u => u.Id == pacienteId && u.TenantId == TenantId);
        if (!pacienteValido)
        {
            TempData["Error"] = "El paciente seleccionado no es válido.";
            return RedirectToAction(nameof(Agendar));
        }

        // Se recibe como epoch milliseconds (no como string ISO) para evitar la conversión implícita
        // a hora local que hace el model binder de DateTime, que rompería el guardado en Postgres (timestamptz).
        var request = new CrearReservaRequest
        {
            ServicioId = servicioId,
            FechaInicioUtc = DateTimeOffset.FromUnixTimeMilliseconds(fechaInicioEpochMs).UtcDateTime,
            Notas = notas
        };

        var resultado = await reservaService.CrearReservaAsync(TenantId, pacienteId, request);
        if (!resultado.EsExitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
            return RedirectToAction(nameof(Agendar));
        }

        TempData["Mensaje"] = "Cita agendada correctamente.";
        return RedirectToAction(nameof(Detalle), new { id = resultado.Valor });
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public IActionResult Calendario() => View();

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> EventosJson(DateTimeOffset desde, DateTimeOffset hasta, Guid? operadorId = null)
    {
        // DateTimeOffset (no DateTime) porque FullCalendar manda ISO 8601 con offset explícito;
        // ligarlo a DateTime dejaría el Kind en Local/Unspecified y Postgres rechaza timestamptz sin Kind=Utc.
        var eventos = await reservaService.ObtenerEventosCalendarioAsync(TenantId, desde.UtcDateTime, hasta.UtcDateTime, operadorId);
        return Json(eventos);
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Detalle(Guid id)
    {
        var detalle = await reservaService.ObtenerDetalleAsync(TenantId, id);
        if (detalle is null) return NotFound();

        var esStaff = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Operador);
        var esPropia = await db.Reservas.AnyAsync(r => r.Id == id && r.ClienteId == UsuarioId);
        if (!esStaff && !esPropia)
            return Forbid();

        if (esStaff)
        {
            ViewBag.Operadores = await ObtenerOperadoresAsync();
            ViewBag.Paciente = await db.Users.SingleAsync(u => u.Id == detalle.ClienteId);
            ViewBag.Aseguradoras = await db.Aseguradoras.Where(a => a.TenantId == TenantId && a.Activa).OrderBy(a => a.Nombre).ToListAsync();
        }

        if (detalle.Estado is EstadoReserva.Confirmada or EstadoReserva.Completada)
            ViewBag.NotaClinica = await notaClinicaService.ObtenerPorReservaAsync(TenantId, id);

        return View(detalle);
    }

    /// <summary>Operadores (staff médico) del tenant actual, para el selector de asignación en el detalle de la cita.</summary>
    private async Task<List<(Guid Id, string Nombre)>> ObtenerOperadoresAsync()
    {
        var operadorRoleId = await db.Roles.Where(r => r.Name == AppRoles.Operador).Select(r => r.Id).SingleOrDefaultAsync();
        if (operadorRoleId == Guid.Empty) return [];

        return await db.Users
            .Where(u => u.TenantId == TenantId && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == operadorRoleId))
            .OrderBy(u => u.NombreCompleto)
            .Select(u => new ValueTuple<Guid, string>(u.Id, u.NombreCompleto))
            .ToListAsync();
    }

    /// <summary>Actualiza la afiliación (EPS/aseguradora) del paciente dueño de esta reserva — el personal la captura al registrarlo, pero puede corregirla después.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ActualizarAfiliacion(Guid id, ActualizarAfiliacionRequest request)
    {
        var reserva = await db.Reservas.SingleOrDefaultAsync(r => r.Id == id && r.TenantId == TenantId);
        if (reserva is null) return NotFound();

        if (request.AseguradoraId is { } aseguradoraId)
        {
            var aseguradoraValida = await db.Aseguradoras.AnyAsync(a => a.Id == aseguradoraId && a.TenantId == TenantId && a.Activa);
            if (!aseguradoraValida)
            {
                TempData["Error"] = "La aseguradora seleccionada no es válida.";
                return RedirectToAction(nameof(Detalle), new { id });
            }
        }

        var paciente = await db.Users.SingleAsync(u => u.Id == reserva.ClienteId);
        paciente.AseguradoraId = request.AseguradoraId;
        paciente.NumeroAfiliacion = request.NumeroAfiliacion;
        paciente.RegimenAfiliacion = request.RegimenAfiliacion;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = "Afiliación actualizada.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AsignarOperador(Guid id, Guid? operadorId)
    {
        var reserva = await db.Reservas.SingleOrDefaultAsync(r => r.Id == id && r.TenantId == TenantId);
        if (reserva is null) return NotFound();

        if (operadorId is { } nuevoOperadorId)
        {
            var esOperadorValido = await ObtenerOperadoresAsync();
            if (esOperadorValido.All(o => o.Id != nuevoOperadorId))
            {
                TempData["Error"] = "El operador seleccionado no pertenece a este negocio.";
                return RedirectToAction(nameof(Detalle), new { id });
            }

            var hayCruce = await reservaService.HayCruceHorarioAsync(TenantId, new DisponibilidadRequest
            {
                ServicioId = reserva.ServicioId,
                OperadorId = nuevoOperadorId,
                FechaInicioUtc = reserva.FechaInicioUtc,
                FechaFinUtc = reserva.FechaFinUtc,
                ExcluirReservaId = reserva.Id
            });

            if (hayCruce)
            {
                TempData["Error"] = "Ese operador ya tiene otra reserva en ese horario.";
                return RedirectToAction(nameof(Detalle), new { id });
            }
        }

        reserva.OperadorId = operadorId;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = operadorId is null ? "Se quitó el operador asignado." : "Operador asignado correctamente.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(Guid id, string? motivo)
    {
        var resultado = await reservaService.CancelarReservaAsync(TenantId, id, UsuarioId, motivo ?? "Cancelada por el usuario.");
        TempData[resultado.EsExitoso ? "Mensaje" : "Error"] = resultado.EsExitoso
            ? "La reserva fue cancelada."
            : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    public async Task<IActionResult> Reprogramar(Guid id)
    {
        var detalle = await reservaService.ObtenerDetalleAsync(TenantId, id);
        if (detalle is null) return NotFound();

        if (detalle.Estado is not (EstadoReserva.Pendiente or EstadoReserva.Confirmada))
        {
            TempData["Error"] = "Solo se pueden reprogramar reservas Pendientes o Confirmadas.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        ViewBag.ReservaId = id;
        return View(detalle);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reprogramar(Guid id, long nuevaFechaEpochMs)
    {
        var nuevaFechaUtc = DateTimeOffset.FromUnixTimeMilliseconds(nuevaFechaEpochMs).UtcDateTime;
        var resultado = await reservaService.ReprogramarReservaAsync(TenantId, id, nuevaFechaUtc);

        TempData[resultado.EsExitoso ? "Mensaje" : "Error"] = resultado.EsExitoso
            ? "La reserva fue reprogramada."
            : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Operador)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmar(Guid id)
    {
        var resultado = await reservaService.ConfirmarReservaAsync(TenantId, id);
        TempData[resultado.EsExitoso ? "Mensaje" : "Error"] = resultado.EsExitoso
            ? "La reserva fue confirmada."
            : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Detalle), new { id });
    }
}

/// <summary>Quién está mirando la agenda pública de una institución.</summary>
public enum SesionAutoagenda
{
    Anonimo,
    Paciente,
    Personal,
    OtraInstitucion
}
