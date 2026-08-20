using NexusCol.Application.Common;
using NexusCol.Application.DTOs;

namespace NexusCol.Application.Interfaces;

public interface INotaClinicaService
{
    /// <summary>Crea o actualiza (upsert) la nota clínica de una reserva puntual. Solo una por reserva.</summary>
    Task<Result> GuardarAsync(Guid tenantId, Guid reservaId, Guid operadorId, GuardarNotaClinicaRequest request, CancellationToken ct = default);

    Task<NotaClinicaDto?> ObtenerPorReservaAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default);

    /// <summary>Todas las consultas (con o sin nota escrita todavía) de un paciente, más reciente primero.</summary>
    Task<List<HistorialClinicoItemDto>> ObtenerHistorialPacienteAsync(Guid tenantId, Guid pacienteId, CancellationToken ct = default);
}
