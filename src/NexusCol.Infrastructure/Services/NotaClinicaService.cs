using Microsoft.EntityFrameworkCore;
using NexusCol.Application.Common;
using NexusCol.Application.DTOs;
using NexusCol.Application.Interfaces;
using NexusCol.Application.Validation;
using NexusCol.Domain.Entities;
using NexusCol.Domain.Enums;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Services;

public class NotaClinicaService(ApplicationDbContext db) : INotaClinicaService
{
    private static readonly EstadoReserva[] EstadosConEncuentroClinico = [EstadoReserva.Confirmada, EstadoReserva.Completada];

    public async Task<Result> GuardarAsync(Guid tenantId, Guid reservaId, Guid operadorId, GuardarNotaClinicaRequest request, CancellationToken ct = default)
    {
        var reserva = await db.Reservas.SingleOrDefaultAsync(r => r.Id == reservaId && r.TenantId == tenantId, ct);
        if (reserva is null)
            return Result.Fallo("La reserva no existe.");

        if (!EstadosConEncuentroClinico.Contains(reserva.Estado))
            return Result.Fallo("Solo se puede registrar una nota clínica para citas Confirmadas o Completadas.");

        if (string.IsNullOrWhiteSpace(request.MotivoConsulta))
            return Result.Fallo("El motivo de la consulta es obligatorio.");

        if (!string.IsNullOrWhiteSpace(request.DiagnosticoCie10) && !Cie10Validator.EsValido(request.DiagnosticoCie10))
            return Result.Fallo("El código CIE-10 no tiene un formato válido (ej: J00, E11.9).");

        var nota = await db.NotasClinicas.SingleOrDefaultAsync(n => n.ReservaId == reservaId && n.TenantId == tenantId, ct);

        if (nota is null)
        {
            nota = new NotaClinica
            {
                TenantId = tenantId,
                ReservaId = reservaId,
                PacienteId = reserva.ClienteId
            };
            db.NotasClinicas.Add(nota);
        }

        nota.OperadorId = operadorId;
        nota.MotivoConsulta = request.MotivoConsulta.Trim();
        nota.DiagnosticoCie10 = request.DiagnosticoCie10?.Trim().ToUpperInvariant();
        nota.DiagnosticoDescripcion = request.DiagnosticoDescripcion?.Trim();
        nota.Tratamiento = request.Tratamiento?.Trim();
        nota.Observaciones = request.Observaciones?.Trim();

        await db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    public async Task<NotaClinicaDto?> ObtenerPorReservaAsync(Guid tenantId, Guid reservaId, CancellationToken ct = default)
    {
        var nota = await db.NotasClinicas.SingleOrDefaultAsync(n => n.ReservaId == reservaId && n.TenantId == tenantId, ct);
        if (nota is null) return null;

        var operador = await db.Users.SingleOrDefaultAsync(u => u.Id == nota.OperadorId, ct);
        return MapearDto(nota, operador?.NombreCompleto ?? "(desconocido)");
    }

    public async Task<List<HistorialClinicoItemDto>> ObtenerHistorialPacienteAsync(Guid tenantId, Guid pacienteId, CancellationToken ct = default)
    {
        var reservas = await db.Reservas
            .Include(r => r.Servicio)
            .Where(r => r.TenantId == tenantId && r.ClienteId == pacienteId && EstadosConEncuentroClinico.Contains(r.Estado))
            .OrderByDescending(r => r.FechaInicioUtc)
            .ToListAsync(ct);

        if (reservas.Count == 0) return [];

        var reservaIds = reservas.Select(r => r.Id).ToList();
        var notas = await db.NotasClinicas.Where(n => n.TenantId == tenantId && reservaIds.Contains(n.ReservaId)).ToListAsync(ct);
        var operadorIds = notas.Select(n => n.OperadorId).Distinct().ToList();
        var nombresOperadores = await db.Users.Where(u => operadorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NombreCompleto, ct);

        return reservas.Select(r =>
        {
            var nota = notas.SingleOrDefault(n => n.ReservaId == r.Id);
            return new HistorialClinicoItemDto
            {
                ReservaId = r.Id,
                FechaConsultaUtc = r.FechaInicioUtc,
                ServicioNombre = r.Servicio.Nombre,
                Nota = nota is null ? null : MapearDto(nota, nombresOperadores.GetValueOrDefault(nota.OperadorId, "(desconocido)"))
            };
        }).ToList();
    }

    private static NotaClinicaDto MapearDto(NotaClinica nota, string operadorNombre) => new()
    {
        Id = nota.Id,
        ReservaId = nota.ReservaId,
        MotivoConsulta = nota.MotivoConsulta,
        DiagnosticoCie10 = nota.DiagnosticoCie10,
        DiagnosticoDescripcion = nota.DiagnosticoDescripcion,
        Tratamiento = nota.Tratamiento,
        Observaciones = nota.Observaciones,
        OperadorNombre = operadorNombre,
        CreatedAtUtc = nota.CreatedAtUtc,
        UpdatedAtUtc = nota.UpdatedAtUtc
    };
}
