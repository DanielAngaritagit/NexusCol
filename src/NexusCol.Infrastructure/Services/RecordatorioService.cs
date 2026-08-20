using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Identity;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

/// <summary>
/// Job periódico (disparado por Hangfire, ver Program.cs) que manda el recordatorio de cita por correo,
/// SMS y WhatsApp. No corre dentro de un request HTTP, así que no hay tenant "actual" resuelto — por eso
/// consulta con IgnoreQueryFilters() y recorre todos los tenants en una sola pasada.
/// </summary>
public class RecordatorioService(
    ApplicationDbContext db,
    IEmailService emailService,
    ISmsService smsService,
    IWhatsAppService whatsAppService,
    IOptions<RecordatorioSettings> settings,
    ILogger<RecordatorioService> logger) : IRecordatorioService
{
    private static readonly EstadoReserva[] EstadosElegibles = [EstadoReserva.Pendiente, EstadoReserva.Confirmada];

    public async Task<int> EnviarRecordatoriosPendientesAsync(CancellationToken ct = default)
    {
        var ahora = DateTime.UtcNow;
        var limite = ahora.AddHours(settings.Value.HorasAntes);

        var reservas = await db.Reservas
            .IgnoreQueryFilters()
            .Include(r => r.Servicio)
            .Include(r => r.Tenant)
            .Where(r => r.RecordatorioEnviadoUtc == null &&
                        EstadosElegibles.Contains(r.Estado) &&
                        r.FechaInicioUtc > ahora && r.FechaInicioUtc <= limite)
            .ToListAsync(ct);

        if (reservas.Count == 0) return 0;

        foreach (var reserva in reservas)
        {
            var paciente = await db.Users.SingleOrDefaultAsync(u => u.Id == reserva.ClienteId, ct);
            if (paciente is null)
            {
                logger.LogWarning("Reserva {ReservaId}: el paciente {ClienteId} ya no existe, se omite el recordatorio.", reserva.Id, reserva.ClienteId);
                reserva.RecordatorioEnviadoUtc = ahora;
                continue;
            }

            await EnviarPorCorreoAsync(reserva, paciente, ct);
            await EnviarPorSmsAsync(reserva, paciente, ct);
            await EnviarPorWhatsAppAsync(reserva, paciente, ct);

            // Se marca como enviado aunque algún canal individual haya fallado (quedó logueado el error
            // puntual): reintentar en la siguiente pasada del job mandaría duplicados por los canales que
            // sí funcionaron, y la cita ya no cambia de horario por esto.
            reserva.RecordatorioEnviadoUtc = ahora;
        }

        await db.SaveChangesAsync(ct);
        return reservas.Count;
    }

    private async Task EnviarPorCorreoAsync(Reserva reserva, ApplicationUser paciente, CancellationToken ct)
    {
        if (paciente.Email is null) return;

        try
        {
            var (asunto, html) = PlantillasCorreo.RecordatorioCita(reserva.Tenant, paciente.NombreCompleto, reserva.Servicio, reserva.FechaInicioUtc);
            await emailService.EnviarAsync(paciente.Email, paciente.NombreCompleto, asunto, html, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar el recordatorio por correo de la reserva {ReservaId}.", reserva.Id);
        }
    }

    private async Task EnviarPorSmsAsync(Reserva reserva, ApplicationUser paciente, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paciente.PhoneNumber)) return;

        try
        {
            var texto = PlantillasCorreo.RecordatorioTexto(reserva.Tenant, reserva.Servicio, reserva.FechaInicioUtc);
            await smsService.EnviarAsync(paciente.PhoneNumber, texto, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar el recordatorio por SMS de la reserva {ReservaId}.", reserva.Id);
        }
    }

    private async Task EnviarPorWhatsAppAsync(Reserva reserva, ApplicationUser paciente, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paciente.PhoneNumber)) return;

        try
        {
            var texto = PlantillasCorreo.RecordatorioTexto(reserva.Tenant, reserva.Servicio, reserva.FechaInicioUtc);
            await whatsAppService.EnviarAsync(paciente.PhoneNumber, texto, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar el recordatorio por WhatsApp de la reserva {ReservaId}.", reserva.Id);
        }
    }
}
