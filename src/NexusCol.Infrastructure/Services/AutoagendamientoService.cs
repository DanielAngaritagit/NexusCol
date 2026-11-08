using Microsoft.EntityFrameworkCore;
using NexusCol.Application.Common;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Domain.Common;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

public class AutoagendamientoService(ApplicationDbContext db, IReservaService reservaService) : IAutoagendamientoService
{
    private const int MaxLargoNotas = 500;

    private static DateOnly HoyEnColombia() => DateOnly.FromDateTime(DateTime.UtcNow.AHoraColombia());

    private Task<bool> AgendaEnLineaActivaAsync(Guid tenantId, CancellationToken ct) =>
        db.Tenants.AnyAsync(t => t.Id == tenantId && t.Activo && t.PermiteAutoagendamiento, ct);

    public async Task<List<DateTime>> ObtenerHorariosAsync(Guid tenantId, Guid servicioId, DateOnly fecha, CancellationToken ct = default)
    {
        if (!await AgendaEnLineaActivaAsync(tenantId, ct)) return [];

        var hoy = HoyEnColombia();
        if (fecha < hoy || fecha > hoy.AddDays(IAutoagendamientoService.DiasMaximosAnticipacion)) return [];

        return await reservaService.ObtenerHorariosDisponiblesAsync(tenantId, servicioId, fecha, ct: ct);
    }

    public async Task<Result<Guid>> AgendarAsync(Guid tenantId, Guid pacienteId, Guid servicioId, DateTime fechaInicioUtc, string? notas, CancellationToken ct = default)
    {
        if (!await AgendaEnLineaActivaAsync(tenantId, ct))
            return Result<Guid>.Fallo("Esta institución no tiene la agenda en línea activa. Comunícate con ella para agendar.");

        var pacienteEsDeLaInstitucion = await db.Users.AnyAsync(u => u.Id == pacienteId && u.TenantId == tenantId, ct);
        if (!pacienteEsDeLaInstitucion)
            return Result<Guid>.Fallo("Tu cuenta no pertenece a esta institución.");

        var ahora = DateTime.UtcNow;
        var citasFuturas = await db.Reservas.CountAsync(r =>
            r.TenantId == tenantId && r.ClienteId == pacienteId && r.FechaInicioUtc > ahora &&
            (r.Estado == EstadoReserva.Pendiente || r.Estado == EstadoReserva.Confirmada), ct);
        if (citasFuturas >= IAutoagendamientoService.MaxCitasFuturasPorPaciente)
            return Result<Guid>.Fallo($"Ya tienes {citasFuturas} citas próximas. Para agendar otra, cancela alguna o comunícate con la institución.");

        var fechaUtc = DateTime.SpecifyKind(fechaInicioUtc, DateTimeKind.Utc);
        var fechaLocal = DateOnly.FromDateTime(fechaUtc.AHoraColombia());
        if (fechaLocal > HoyEnColombia().AddDays(IAutoagendamientoService.DiasMaximosAnticipacion))
            return Result<Guid>.Fallo($"Solo puedes agendar hasta {IAutoagendamientoService.DiasMaximosAnticipacion} días hacia adelante.");

        // Solo un horario que el sistema ofrecería ahora mismo. Sin esto, un POST armado a mano podría agendar a
        // las 3 a. m. o a una hora desalineada: CrearReservaAsync solo revisa que sea futuro y que no se cruce.
        var libres = await reservaService.ObtenerHorariosDisponiblesAsync(tenantId, servicioId, fechaLocal, ct: ct);
        if (!libres.Contains(fechaUtc))
            return Result<Guid>.Fallo("Ese horario ya no está disponible. Elige otro, por favor.");

        var notasLimpias = string.IsNullOrWhiteSpace(notas) ? null : notas.Trim();
        if (notasLimpias is { Length: > MaxLargoNotas }) notasLimpias = notasLimpias[..MaxLargoNotas];

        return await reservaService.CrearReservaAsync(tenantId, pacienteId, new CrearReservaRequest
        {
            ServicioId = servicioId,
            FechaInicioUtc = fechaUtc,
            Notas = notasLimpias
        }, ct);
    }

    public async Task<DateOnly> DiaInicialAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId, ct);
        var ahoraLocal = DateTime.UtcNow.AHoraColombia();
        var hoy = DateOnly.FromDateTime(ahoraLocal);

        var dia = tenant.EsDiaLaboral(hoy.DayOfWeek) && TimeOnly.FromDateTime(ahoraLocal) < tenant.HoraCierreLocal ? hoy : hoy.AddDays(1);
        for (var i = 0; i < 7 && !tenant.EsDiaLaboral(dia.DayOfWeek); i++) dia = dia.AddDays(1);
        return dia;
    }
}
