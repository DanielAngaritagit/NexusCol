namespace NexusCol.Application.DTOs;

public class GuardarNotaClinicaRequest
{
    public string MotivoConsulta { get; set; } = string.Empty;
    public string? DiagnosticoCie10 { get; set; }
    public string? DiagnosticoDescripcion { get; set; }
    public string? Tratamiento { get; set; }
    public string? Observaciones { get; set; }
}

public class NotaClinicaDto
{
    public Guid Id { get; set; }
    public Guid ReservaId { get; set; }
    public string MotivoConsulta { get; set; } = string.Empty;
    public string? DiagnosticoCie10 { get; set; }
    public string? DiagnosticoDescripcion { get; set; }
    public string? Tratamiento { get; set; }
    public string? Observaciones { get; set; }
    public string OperadorNombre { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Una entrada del historial clínico de un paciente: la consulta (reserva) y su nota, si ya se escribió.</summary>
public class HistorialClinicoItemDto
{
    public Guid ReservaId { get; set; }
    public DateTime FechaConsultaUtc { get; set; }
    public string ServicioNombre { get; set; } = string.Empty;
    public NotaClinicaDto? Nota { get; set; }
}
