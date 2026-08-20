using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexusCol.Application.Common;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

public class ReservaService(
    ApplicationDbContext db,
    IEmailService emailService,
    IListaEsperaService listaEsperaService,
    ILogger<ReservaService> logger) : IReservaService
{
    private static readonly EstadoReserva[] EstadosQueBloqueanHorario = [EstadoReserva.Pendiente, EstadoReserva.Confirmada];

    // El horario comercial en sí es configurable por tenant; el offset fijo UTC-5 vive en HorarioColombia.
    private static readonly TimeSpan ZonaHorariaColombia = HorarioColombia.Offset;

    public async Task<bool> HayCruceHorarioAsync(Guid tenantId, DisponibilidadRequest request, CancellationToken ct = default)
    {
        // Sin operador asignado, el solapamiento se evalúa sobre el mismo servicio (ej: un solo consultorio/silla).
        var query = db.Reservas.Where(r =>
            r.TenantId == tenantId &&
            EstadosQueBloqueanHorario.Contains(r.Estado) &&
            (request.ExcluirReservaId == null || r.Id != request.ExcluirReservaId) &&
            r.FechaInicioUtc < request.FechaFinUtc &&
            request.FechaInicioUtc < r.FechaFinUtc);

        query = request.OperadorId is { } operadorId
            ? query.Where(r => r.OperadorId == operadorId)
            : query.Where(r => r.ServicioId == request.ServicioId && r.OperadorId == null);

        return await query.AnyAsync(ct);
    }

    public async Task<Result<Guid>> CrearReservaAsync(Guid tenantId, Guid clienteId, CrearReservaRequest request, CancellationToken ct = default)
    {
        var servicio = await db.Servicios.SingleOrDefaultAsync(s => s.Id == request.ServicioId && s.TenantId == tenantId && s.Activo, ct);
        if (servicio is null)
            return Result<Guid>.Fallo("El servicio solicitado no existe o no está disponible.");

        if (request.FechaInicioUtc <= DateTime.UtcNow)
            return Result<Guid>.Fallo("No es posible reservar en una fecha/hora pasada.");

        var fechaFin = request.FechaInicioUtc.AddMinutes(servicio.DuracionMinutos);

        var disponibilidad = new DisponibilidadRequest
        {
            ServicioId = servicio.Id,
            OperadorId = request.OperadorId,
            FechaInicioUtc = request.FechaInicioUtc,
            FechaFinUtc = fechaFin
        };

        if (await HayCruceHorarioAsync(tenantId, disponibilidad, ct))
            return Result<Guid>.Fallo("El horario seleccionado ya no está disponible. Por favor elige otro.");

        var reserva = new Reserva
        {
            TenantId = tenantId,
            ServicioId = servicio.Id,
            ClienteId = clienteId,
            OperadorId = request.OperadorId,
            FechaInicioUtc = request.FechaInicioUtc,
            FechaFinUtc = fechaFin,
            Estado = EstadoReserva.Pendiente,
            Notas = request.Notas
        };

        db.Reservas.Add(reserva);
        await db.SaveChangesAsync(ct);

        await NotificarCitaAgendadaAsync(tenantId, clienteId, servicio, reserva.FechaInicioUtc, ct);

        return Result<Guid>.Exito(reserva.Id);
    }

    /// <summary>
    /// Envía el correo de confirmación de la cita. Un fallo de correo (SMTP caído, credenciales, etc.) nunca debe
    /// tumbar la creación de la reserva, que ya quedó guardada — por eso se captura y solo se registra en el log.
    /// </summary>
    private async Task NotificarCitaAgendadaAsync(Guid tenantId, Guid clienteId, ServicioReservable servicio, DateTime fechaInicioUtc, CancellationToken ct)
    {
        try
        {
            var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == clienteId, ct);
            if (paciente?.Email is null) return;

            var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);
            var (asunto, html) = PlantillasCorreo.CitaAgendada(tenant, paciente.NombreCompleto, servicio, fechaInicioUtc);

            await emailService.EnviarAsync(paciente.Email, paciente.NombreCompleto, asunto, html, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar el correo de confirmación de la cita para el cliente {ClienteId}.", clienteId);
        }
    }

    public async Task<Result> CancelarReservaAsync(Guid tenantId, Guid reservaId, Guid solicitanteId, string motivo, CancellationToken ct = default)
    {
        var reserva = await db.Reservas.SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);
        if (reserva is null)
            return Result.Fallo("La reserva no existe.");

        if (reserva.Estado is EstadoReserva.Cancelada or EstadoReserva.Completada)
            return Result.Fallo("Esta reserva ya no se puede cancelar.");

        reserva.Estado = EstadoReserva.Cancelada;
        reserva.MotivoCancelacion = motivo;

        await db.SaveChangesAsync(ct);

        await NotificarListaEsperaAsync(tenantId, reserva.ServicioId, reserva.FechaInicioUtc, ct);

        return Result.Exito();
    }

    /// <summary>Igual criterio que las notificaciones de correo: si falla, se loguea y no revierte la cancelación ya guardada.</summary>
    private async Task NotificarListaEsperaAsync(Guid tenantId, Guid servicioId, DateTime fechaLiberadaUtc, CancellationToken ct)
    {
        try
        {
            await listaEsperaService.NotificarCupoLiberadoAsync(tenantId, servicioId, fechaLiberadaUtc, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo notificar a la lista de espera del servicio {ServicioId}.", servicioId);
        }
    }

    public async Task<Result> ConfirmarReservaAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default)
    {
        var reserva = await db.Reservas.SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);
        if (reserva is null)
            return Result.Fallo("La reserva no existe.");

        if (reserva.Estado != EstadoReserva.Pendiente)
            return Result.Fallo("Solo se pueden confirmar reservas en estado Pendiente.");

        reserva.Estado = EstadoReserva.Confirmada;
        await db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    public async Task<Result> ReprogramarReservaAsync(Guid tenantId, Guid reservaId, DateTime nuevaFechaInicioUtc, CancellationToken ct = default)
    {
        var reserva = await db.Reservas.Include(r => r.Servicio).SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);
        if (reserva is null)
            return Result.Fallo("La reserva no existe.");

        if (reserva.Estado is not (EstadoReserva.Pendiente or EstadoReserva.Confirmada))
            return Result.Fallo("Solo se pueden reprogramar reservas Pendientes o Confirmadas.");

        if (nuevaFechaInicioUtc <= DateTime.UtcNow)
            return Result.Fallo("No es posible reprogramar a una fecha/hora pasada.");

        var nuevaFechaFin = nuevaFechaInicioUtc.AddMinutes(reserva.Servicio.DuracionMinutos);

        var hayCruce = await HayCruceHorarioAsync(tenantId, new DisponibilidadRequest
        {
            ServicioId = reserva.ServicioId,
            OperadorId = reserva.OperadorId,
            FechaInicioUtc = nuevaFechaInicioUtc,
            FechaFinUtc = nuevaFechaFin,
            ExcluirReservaId = reserva.Id
        }, ct);

        if (hayCruce)
            return Result.Fallo("El nuevo horario ya no está disponible. Por favor elige otro.");

        var fechaAnteriorUtc = reserva.FechaInicioUtc;
        reserva.FechaInicioUtc = nuevaFechaInicioUtc;
        reserva.FechaFinUtc = nuevaFechaFin;
        await db.SaveChangesAsync(ct);

        await NotificarCitaReprogramadaAsync(tenantId, reserva.ClienteId, reserva.Servicio, fechaAnteriorUtc, nuevaFechaInicioUtc, ct);

        return Result.Exito();
    }

    /// <summary>Igual criterio que NotificarCitaAgendadaAsync: un fallo de correo nunca debe revertir la reprogramación ya guardada.</summary>
    private async Task NotificarCitaReprogramadaAsync(Guid tenantId, Guid clienteId, ServicioReservable servicio, DateTime fechaAnteriorUtc, DateTime fechaNuevaUtc, CancellationToken ct)
    {
        try
        {
            var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == clienteId, ct);
            if (paciente?.Email is null) return;

            var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);
            var (asunto, html) = PlantillasCorreo.CitaReprogramada(tenant, paciente.NombreCompleto, servicio, fechaAnteriorUtc, fechaNuevaUtc);

            await emailService.EnviarAsync(paciente.Email, paciente.NombreCompleto, asunto, html, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar el correo de reprogramación de la cita para el cliente {ClienteId}.", clienteId);
        }
    }

    public async Task<List<ReservaCalendarEventDto>> ObtenerEventosCalendarioAsync(
        Guid tenantId, DateTime desdeUtc, DateTime hastaUtc, Guid? operadorId = null, CancellationToken ct = default)
    {
        var query = db.Reservas
            .Include(r => r.Servicio)
            .Where(r => r.TenantId == tenantId && r.FechaInicioUtc < hastaUtc && r.FechaFinUtc > desdeUtc);

        if (operadorId is not null)
            query = query.Where(r => r.OperadorId == operadorId);

        var reservas = await query.ToListAsync(ct);

        return reservas.Select(r => new ReservaCalendarEventDto
        {
            Id = r.Id,
            Title = r.Servicio.Nombre,
            Start = r.FechaInicioUtc,
            End = r.FechaFinUtc,
            Estado = r.Estado,
            Color = ColorPorEstado(r.Estado)
        }).ToList();
    }

    public async Task<ReservaDetalleDto?> ObtenerDetalleAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default)
    {
        var reserva = await db.Reservas
            .Include(r => r.Servicio)
            .Include(r => r.Pago)
            .SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);

        if (reserva is null) return null;

        var cliente = await db.Users.SingleOrDefaultAsync(u => u.Id == reserva.ClienteId, ct);
        var operador = reserva.OperadorId is { } opId
            ? await db.Users.SingleOrDefaultAsync(u => u.Id == opId, ct)
            : null;

        return new ReservaDetalleDto
        {
            Id = reserva.Id,
            ServicioId = reserva.ServicioId,
            ServicioNombre = reserva.Servicio.Nombre,
            ClienteId = reserva.ClienteId,
            ServicioPrecio = reserva.Servicio.Precio,
            ClienteNombre = cliente?.NombreCompleto ?? "(desconocido)",
            OperadorId = reserva.OperadorId,
            OperadorNombre = operador?.NombreCompleto,
            FechaInicioUtc = reserva.FechaInicioUtc,
            FechaFinUtc = reserva.FechaFinUtc,
            Estado = reserva.Estado,
            Notas = reserva.Notas,
            TienePago = reserva.Pago is not null,
            EstadoPago = reserva.Pago?.Estado
        };
    }

    public async Task<List<DateTime>> ObtenerHorariosDisponiblesAsync(Guid tenantId, Guid servicioId, DateOnly fecha, Guid? operadorId = null, Guid? excluirReservaId = null, CancellationToken ct = default)
    {
        var servicio = await db.Servicios.SingleOrDefaultAsync(s => s.Id == servicioId && s.TenantId == tenantId && s.Activo, ct);
        if (servicio is null) return [];

        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);
        if (!tenant.EsDiaLaboral(fecha.DayOfWeek)) return [];

        var inicioDiaUtc = fecha.ToDateTime(tenant.HoraAperturaLocal, DateTimeKind.Utc) - ZonaHorariaColombia;
        var finDiaUtc = fecha.ToDateTime(tenant.HoraCierreLocal, DateTimeKind.Utc) - ZonaHorariaColombia;

        var reservasDelDia = await db.Reservas
            .Where(r => r.TenantId == tenantId &&
                        EstadosQueBloqueanHorario.Contains(r.Estado) &&
                        (excluirReservaId == null || r.Id != excluirReservaId) &&
                        r.FechaInicioUtc < finDiaUtc && r.FechaFinUtc > inicioDiaUtc &&
                        (operadorId != null ? r.OperadorId == operadorId : r.ServicioId == servicioId && r.OperadorId == null))
            .Select(r => new { r.FechaInicioUtc, r.FechaFinUtc })
            .ToListAsync(ct);

        var duracion = TimeSpan.FromMinutes(servicio.DuracionMinutos);
        var disponibles = new List<DateTime>();
        var ahora = DateTime.UtcNow;

        for (var slot = inicioDiaUtc; slot.Add(duracion) <= finDiaUtc; slot = slot.Add(duracion))
        {
            var slotFin = slot.Add(duracion);
            if (slot <= ahora) continue;

            var seSolapa = reservasDelDia.Any(r => r.FechaInicioUtc < slotFin && slot < r.FechaFinUtc);
            if (!seSolapa) disponibles.Add(slot);
        }

        return disponibles;
    }

    private static string ColorPorEstado(EstadoReserva estado) => estado switch
    {
        EstadoReserva.Pendiente => "#F59E0B",
        EstadoReserva.Confirmada => "#2563EB",
        EstadoReserva.Cancelada => "#9CA3AF",
        EstadoReserva.Completada => "#16A34A",
        EstadoReserva.NoShow => "#DC2626",
        _ => "#2563EB"
    };
}
