namespace NexusCol.Application.Interfaces;

/// <summary>
/// Resuelve el Tenant actual de la petición (por claim del usuario autenticado o por slug en la URL pública),
/// para que el filtro global de EF Core aísle los datos de cada negocio.
/// </summary>
public interface ITenantProvider
{
    Guid? TenantIdActual { get; }

    /// <summary>Resuelve y cachea el tenant de la petición actual (claim del usuario autenticado o slug de la URL). Debe llamarse una vez por request, antes de tocar el DbContext.</summary>
    Task InicializarAsync(CancellationToken ct = default);

    Task<Guid?> ResolverPorSlugAsync(string slug, CancellationToken ct = default);
}
