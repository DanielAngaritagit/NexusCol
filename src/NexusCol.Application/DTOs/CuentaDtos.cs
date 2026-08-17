using NexusCol.Domain.Enums;

namespace NexusCol.Application.DTOs;

public class RegistroClienteRequest
{
    public string NombreCompleto { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public TipoDocumento TipoDocumento { get; set; } = TipoDocumento.CC;
    public string NumeroDocumento { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public bool AceptaHabeasData { get; set; }
    public Guid TenantId { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RecordarSesion { get; set; }
}
