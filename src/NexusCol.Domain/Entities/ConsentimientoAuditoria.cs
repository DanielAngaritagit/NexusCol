using NexusCol.Domain.Common;

namespace NexusCol.Domain.Entities;

/// <summary>
/// Log de auditoría inmutable del consentimiento de tratamiento de datos personales (Ley 1581 de 2012 - Habeas Data).
/// Se crea un registro cada vez que un usuario acepta (o rechaza) el checkbox de autorización, sin importar el resultado.
/// </summary>
public class ConsentimientoAuditoria : BaseTenantEntity
{
    public Guid UsuarioId { get; set; }

    /// <summary>Versión del texto de política de datos que se le mostró al usuario (permite rastrear qué aceptó exactamente).</summary>
    public string VersionPolitica { get; set; } = "1.0";

    public bool Aceptado { get; set; }
    public DateTime FechaHoraUtc { get; set; } = DateTime.UtcNow;
    public string DireccionIp { get; set; } = string.Empty;
    public string? UserAgent { get; set; }
}
