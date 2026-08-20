using NexusCol.Application.Common;
using NexusCol.Application.DTOs;

namespace NexusCol.Application.Interfaces;

public interface IReservaService
{
    /// <summary>true si el rango solicitado se solapa con otra reserva activa del mismo operador (o del mismo servicio si no hay operador).</summary>
    Task<bool> HayCruceHorarioAsync(Guid tenantId, DisponibilidadRequest request, CancellationToken ct = default);

    Task<Result<Guid>> CrearReservaAsync(Guid tenantId, Guid clienteId, CrearReservaRequest request, CancellationToken ct = default);

    Task<Result> CancelarReservaAsync(Guid tenantId, Guid reservaId, Guid solicitanteId, string motivo, CancellationToken ct = default);

    Task<Result> ConfirmarReservaAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default);

    /// <summary>Mueve una reserva Pendiente o Confirmada a un nuevo horario, validando cruce contra el mismo operador/servicio.</summary>
    Task<Result> ReprogramarReservaAsync(Guid tenantId, Guid reservaId, DateTime nuevaFechaInicioUtc, CancellationToken ct = default);

    Task<List<ReservaCalendarEventDto>> ObtenerEventosCalendarioAsync(Guid tenantId, DateTime desdeUtc, DateTime hastaUtc, Guid? operadorId = null, CancellationToken ct = default);

    Task<ReservaDetalleDto?> ObtenerDetalleAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default);

    /// <summary>Franjas horarias (en UTC) disponibles para un servicio en una fecha, dentro del horario comercial fijo (8:00-18:00 hora Colombia).</summary>
    Task<List<DateTime>> ObtenerHorariosDisponiblesAsync(Guid tenantId, Guid servicioId, DateOnly fecha, Guid? operadorId = null, Guid? excluirReservaId = null, CancellationToken ct = default);
}
