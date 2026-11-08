using NexusCol.Application.Common;

namespace NexusCol.Application.Interfaces;

/// <summary>
/// Agenda en línea: el paciente agenda su propia cita desde la página pública de la institución, con las mismas
/// reglas de horario y cruces que usa el personal. Solo funciona si la institución activó
/// Tenant.PermiteAutoagendamiento.
/// </summary>
public interface IAutoagendamientoService
{
    /// <summary>Tope de citas futuras sin atender por paciente, para que nadie acapare la agenda.</summary>
    const int MaxCitasFuturasPorPaciente = 3;

    /// <summary>Hasta cuántos días hacia adelante puede agendar el paciente.</summary>
    const int DiasMaximosAnticipacion = 60;

    /// <summary>
    /// Horarios libres (UTC) para un servicio en una fecha local de Colombia. Vacío si la institución no tiene la
    /// agenda en línea activa o si la fecha está fuera de [hoy, hoy + DiasMaximosAnticipacion].
    /// </summary>
    Task<List<DateTime>> ObtenerHorariosAsync(Guid tenantId, Guid servicioId, DateOnly fecha, CancellationToken ct = default);

    /// <summary>
    /// Crea la cita del paciente. Solo acepta un horario que el sistema ofrecería en este momento (dentro del
    /// horario de atención, alineado a la duración del servicio y libre), nunca una hora arbitraria.
    /// </summary>
    Task<Result<Guid>> AgendarAsync(Guid tenantId, Guid pacienteId, Guid servicioId, DateTime fechaInicioUtc, string? notas, CancellationToken ct = default);

    /// <summary>Día con el que abre la pantalla: hoy si todavía se atiende hoy; si no, el siguiente día laboral.</summary>
    Task<DateOnly> DiaInicialAsync(Guid tenantId, CancellationToken ct = default);
}
