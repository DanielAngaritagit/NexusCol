namespace NexusCol.Application.DTOs;

/// <summary>Resultado de búsqueda de pacientes para que el personal (Admin/Operador) agende una cita en su nombre.</summary>
public record PacienteBusquedaDto(Guid Id, string NombreCompleto, string NumeroDocumento, string Email);
