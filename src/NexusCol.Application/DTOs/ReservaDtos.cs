using NexusCol.Domain.Enums;

namespace NexusCol.Application.DTOs;

public class CrearReservaRequest
{
    public Guid ServicioId { get; set; }
    public Guid? OperadorId { get; set; }
    public DateTime FechaInicioUtc { get; set; }
    public string? Notas { get; set; }
}

/// <summary>Evento en formato compatible con FullCalendar.js (título, start/end en ISO 8601, color, etc.).</summary>
public class ReservaCalendarEventDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public string Color { get; set; } = "#2563EB";
    public EstadoReserva Estado { get; set; }
}

public class ReservaDetalleDto
{
    public Guid Id { get; set; }
    public Guid ServicioId { get; set; }
    public string ServicioNombre { get; set; } = string.Empty;
    public decimal ServicioPrecio { get; set; }
    public Guid ClienteId { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
    public Guid? OperadorId { get; set; }
    public string? OperadorNombre { get; set; }
    public DateTime FechaInicioUtc { get; set; }
    public DateTime FechaFinUtc { get; set; }
    public EstadoReserva Estado { get; set; }
    public string? Notas { get; set; }
    public bool TienePago { get; set; }
    public EstadoPago? EstadoPago { get; set; }
}

public class DisponibilidadRequest
{
    public Guid ServicioId { get; set; }
    public Guid? OperadorId { get; set; }
    public DateTime FechaInicioUtc { get; set; }
    public DateTime FechaFinUtc { get; set; }
    public Guid? ExcluirReservaId { get; set; }
}
