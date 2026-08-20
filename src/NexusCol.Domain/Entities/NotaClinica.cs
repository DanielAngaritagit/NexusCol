using NexusCol.Domain.Common;

namespace NexusCol.Domain.Entities;

/// <summary>
/// Nota de evolución clínica de una consulta puntual — una por reserva (1:1). Reemplaza el uso del campo
/// libre Reserva.Notas para el registro clínico real; Notas queda para observaciones administrativas del
/// agendamiento (ej: "pidió turno por teléfono"), no para historia clínica.
/// </summary>
public class NotaClinica : BaseTenantEntity
{
    public Guid ReservaId { get; set; }
    public Reserva Reserva { get; set; } = null!;

    /// <summary>Denormalizado desde Reserva.ClienteId para poder listar el historial completo de un paciente sin recorrer todas sus reservas.</summary>
    public Guid PacienteId { get; set; }

    /// <summary>Quién la escribió/editó por última vez (el médico que atendió, no necesariamente el asignado originalmente).</summary>
    public Guid OperadorId { get; set; }

    public string MotivoConsulta { get; set; } = string.Empty;

    /// <summary>Código CIE-10 (ej: "J00"), formato validado pero sin catálogo completo cargado — ver Cie10Validator.</summary>
    public string? DiagnosticoCie10 { get; set; }
    public string? DiagnosticoDescripcion { get; set; }

    public string? Tratamiento { get; set; }
    public string? Observaciones { get; set; }

    public Tenant Tenant { get; set; } = null!;
}
