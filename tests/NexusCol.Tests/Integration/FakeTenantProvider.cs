using NexusCol.Application.Interfaces;

namespace NexusCol.Tests.Integration;

/// <summary>
/// Sustituto de ITenantProvider para pruebas de integración: en producción se resuelve desde el claim del
/// usuario autenticado o el slug de la URL (ver NexusCol.Infrastructure.Identity.TenantProvider), pero acá
/// no hay HttpContext — se fija el tenant "actual" a mano para simular estar logueado como esa institución.
/// </summary>
public class FakeTenantProvider : ITenantProvider
{
    public Guid? TenantIdActual { get; set; }

    public Task InicializarAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<Guid?> ResolverPorSlugAsync(string slug, CancellationToken ct = default) => Task.FromResult<Guid?>(null);
}
