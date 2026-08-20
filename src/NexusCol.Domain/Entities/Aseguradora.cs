using NexusCol.Domain.Common;

namespace NexusCol.Domain.Entities;

/// <summary>
/// Una EPS/aseguradora que el negocio (tenant) acepta. El paciente afiliado a una de estas paga solo el
/// copago (el resto lo "cubre" la aseguradora, de forma simulada — no hay integración real con la EPS,
/// autorizaciones ni glosas; es un checkout de particular con el precio ajustado).
/// </summary>
public class Aseguradora : BaseTenantEntity
{
    public string Nombre { get; set; } = string.Empty;
    public string Nit { get; set; } = string.Empty;

    /// <summary>Porcentaje del valor del servicio que cubre la aseguradora (0-100). El resto es el copago del paciente.</summary>
    public decimal PorcentajeCobertura { get; set; } = 100m;

    public bool Activa { get; set; } = true;

    public Tenant Tenant { get; set; } = null!;
}
