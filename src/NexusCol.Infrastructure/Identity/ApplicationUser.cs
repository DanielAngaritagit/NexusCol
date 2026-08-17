using Microsoft.AspNetCore.Identity;
using NexusCol.Domain.Enums;

namespace NexusCol.Infrastructure.Identity;

/// <summary>
/// Usuario de ASP.NET Core Identity extendido con los datos que exige el negocio colombiano:
/// documento de identidad válido (CC/NIT/CE) y el tenant al que pertenece.
/// SuperAdmin es el único rol con TenantId nulo (administra la plataforma, no un negocio puntual).
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public string NombreCompleto { get; set; } = string.Empty;
    public TipoDocumento TipoDocumento { get; set; }
    public string NumeroDocumento { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }

    public bool AceptoHabeasData { get; set; }
    public DateTime? FechaAceptacionHabeasData { get; set; }

    public bool Activo { get; set; } = true;
    public DateTime FechaRegistroUtc { get; set; } = DateTime.UtcNow;
}
