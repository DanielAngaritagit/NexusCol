using NexusCol.Domain.Enums;

namespace NexusCol.Application.DTOs;

public class AgregarAListaEsperaRequest
{
    public Guid ServicioId { get; set; }
    public Guid ClienteId { get; set; }
    public DateOnly? FechaDeseada { get; set; }
    public string? Notas { get; set; }
}

public class ListaEsperaItemDto
{
    public Guid Id { get; set; }
    public string ServicioNombre { get; set; } = string.Empty;
    public string ClienteNombre { get; set; } = string.Empty;
    public string ClienteDocumento { get; set; } = string.Empty;
    public DateOnly? FechaDeseada { get; set; }
    public EstadoListaEspera Estado { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? NotificadaUtc { get; set; }
    public string? Notas { get; set; }
}
