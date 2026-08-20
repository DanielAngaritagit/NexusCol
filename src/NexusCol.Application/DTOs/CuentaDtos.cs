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

    /// <summary>Afiliación a EPS/aseguradora (opcional). Sin esto, el paciente queda como particular (paga el 100% en el checkout).</summary>
    public Guid? AseguradoraId { get; set; }
    public string? NumeroAfiliacion { get; set; }
    public RegimenSalud? RegimenAfiliacion { get; set; }
}

/// <summary>Para actualizar la afiliación de un paciente ya registrado (el personal la captura al registrarlo, pero puede cambiar después).</summary>
public class ActualizarAfiliacionRequest
{
    public Guid? AseguradoraId { get; set; }
    public string? NumeroAfiliacion { get; set; }
    public RegimenSalud? RegimenAfiliacion { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RecordarSesion { get; set; }
}
