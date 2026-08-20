using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexusCol.Application.Common;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

public class ListaEsperaService(
    ApplicationDbContext db,
    IEmailService emailService,
    ISmsService smsService,
    IWhatsAppService whatsAppService,
    ILogger<ListaEsperaService> logger) : IListaEsperaService
{
    /// <summary>Cuántas personas de la lista se notifican por cada cupo liberado (más de una, porque no todas contestan/aceptan).</summary>
    private const int CandidatosPorCupo = 3;

    public async Task<Result<Guid>> AgregarAsync(Guid tenantId, AgregarAListaEsperaRequest request, CancellationToken ct = default)
    {
        var servicioExiste = await db.Servicios.AnyAsync(s => s.Id == request.ServicioId && s.TenantId == tenantId, ct);
        if (!servicioExiste)
            return Result<Guid>.Fallo("El servicio solicitado no existe.");

        var pacienteExiste = await db.Users.AnyAsync(u => u.Id == request.ClienteId && u.TenantId == tenantId, ct);
        if (!pacienteExiste)
            return Result<Guid>.Fallo("El paciente seleccionado no es válido.");

        var yaEnEspera = await db.ListasEspera.AnyAsync(l =>
            l.TenantId == tenantId && l.ServicioId == request.ServicioId && l.ClienteId == request.ClienteId &&
            l.Estado == EstadoListaEspera.Activa, ct);
        if (yaEnEspera)
            return Result<Guid>.Fallo("Ese paciente ya está en la lista de espera de este servicio.");

        var entrada = new ListaEspera
        {
            TenantId = tenantId,
            ServicioId = request.ServicioId,
            ClienteId = request.ClienteId,
            FechaDeseada = request.FechaDeseada,
            Notas = request.Notas
        };

        db.ListasEspera.Add(entrada);
        await db.SaveChangesAsync(ct);

        return Result<Guid>.Exito(entrada.Id);
    }

    public async Task<List<ListaEsperaItemDto>> ObtenerActivasAsync(Guid tenantId, CancellationToken ct = default)
    {
        var entradas = await db.ListasEspera
            .Include(l => l.Servicio)
            .Where(l => l.TenantId == tenantId && (l.Estado == EstadoListaEspera.Activa || l.Estado == EstadoListaEspera.Notificada))
            .OrderBy(l => l.ServicioId).ThenBy(l => l.CreatedAtUtc)
            .ToListAsync(ct);

        var resultado = new List<ListaEsperaItemDto>();
        foreach (var entrada in entradas)
        {
            var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == entrada.ClienteId, ct);
            resultado.Add(new ListaEsperaItemDto
            {
                Id = entrada.Id,
                ServicioNombre = entrada.Servicio.Nombre,
                ClienteNombre = paciente?.NombreCompleto ?? "(desconocido)",
                ClienteDocumento = paciente?.NumeroDocumento ?? "",
                FechaDeseada = entrada.FechaDeseada,
                Estado = entrada.Estado,
                CreatedAtUtc = entrada.CreatedAtUtc,
                NotificadaUtc = entrada.NotificadaUtc,
                Notas = entrada.Notas
            });
        }

        return resultado;
    }

    public async Task<Result> CancelarAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        var entrada = await db.ListasEspera.SingleOrDefaultAsync(l => l.Id == id && l.TenantId == tenantId, ct);
        if (entrada is null)
            return Result.Fallo("El registro no existe.");

        entrada.Estado = EstadoListaEspera.Cancelada;
        await db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    public async Task NotificarCupoLiberadoAsync(Guid tenantId, Guid servicioId, DateTime fechaLiberadaUtc, CancellationToken ct = default)
    {
        var fechaLocal = DateOnly.FromDateTime(fechaLiberadaUtc.AHoraColombia());

        var candidatos = await db.ListasEspera
            .Include(l => l.Servicio)
            .Where(l => l.TenantId == tenantId && l.ServicioId == servicioId && l.Estado == EstadoListaEspera.Activa &&
                        (l.FechaDeseada == null || l.FechaDeseada == fechaLocal))
            .OrderBy(l => l.CreatedAtUtc)
            .Take(CandidatosPorCupo)
            .ToListAsync(ct);

        if (candidatos.Count == 0) return;

        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);
        var ahora = DateTime.UtcNow;

        foreach (var candidato in candidatos)
        {
            var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == candidato.ClienteId, ct);
            if (paciente is null) continue;

            await NotificarPorCorreoAsync(tenant, paciente, candidato.Servicio, ct);
            await NotificarPorSmsAsync(tenant, paciente, candidato.Servicio, ct);
            await NotificarPorWhatsAppAsync(tenant, paciente, candidato.Servicio, ct);

            candidato.Estado = EstadoListaEspera.Notificada;
            candidato.NotificadaUtc = ahora;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task NotificarPorCorreoAsync(Tenant tenant, ApplicationUser paciente, ServicioReservable servicio, CancellationToken ct)
    {
        if (paciente.Email is null) return;
        try
        {
            var (asunto, html) = PlantillasCorreo.CupoListaEsperaDisponible(tenant, paciente.NombreCompleto, servicio);
            await emailService.EnviarAsync(paciente.Email, paciente.NombreCompleto, asunto, html, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo notificar por correo el cupo liberado al paciente {ClienteId}.", paciente.Id);
        }
    }

    private async Task NotificarPorSmsAsync(Tenant tenant, ApplicationUser paciente, ServicioReservable servicio, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paciente.PhoneNumber)) return;
        try
        {
            await smsService.EnviarAsync(paciente.PhoneNumber, PlantillasCorreo.CupoListaEsperaTexto(tenant, servicio), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo notificar por SMS el cupo liberado al paciente {ClienteId}.", paciente.Id);
        }
    }

    private async Task NotificarPorWhatsAppAsync(Tenant tenant, ApplicationUser paciente, ServicioReservable servicio, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paciente.PhoneNumber)) return;
        try
        {
            await whatsAppService.EnviarAsync(paciente.PhoneNumber, PlantillasCorreo.CupoListaEsperaTexto(tenant, servicio), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo notificar por WhatsApp el cupo liberado al paciente {ClienteId}.", paciente.Id);
        }
    }
}
