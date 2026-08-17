using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCol.Application.Interfaces;
using NexusCol.Infrastructure.Persistence;

namespace NexusCol.Infrastructure.Identity;

/// <summary>
/// Servicio con ciclo de vida "scoped" (uno por request) que resuelve el tenant actual.
/// Usa IServiceProvider (no ApplicationDbContext directo) para evitar el ciclo de dependencias
/// DbContext -> ITenantProvider -> DbContext.
/// </summary>
public class TenantProvider(IHttpContextAccessor httpContextAccessor, IServiceProvider serviceProvider) : ITenantProvider
{
    private Guid? _tenantId;
    private bool _inicializado;

    public Guid? TenantIdActual => _tenantId;

    public async Task InicializarAsync(CancellationToken ct = default)
    {
        if (_inicializado) return;
        _inicializado = true;

        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null) return;

        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            var claim = httpContext.User.FindFirst(ClaimsPersonalizados.TenantId)?.Value;
            if (Guid.TryParse(claim, out var tenantIdDeClaim))
            {
                _tenantId = tenantIdDeClaim;
                return;
            }
        }

        // Usuario anónimo (o SuperAdmin sin tenant): intentamos resolver por slug en la ruta o querystring
        // para la página pública de reservas de un negocio (ej: /reservar/clinica-vitalis).
        var slug = httpContext.GetRouteValue("tenant")?.ToString()
                   ?? httpContext.Request.Query["tenant"].FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(slug))
        {
            _tenantId = await ResolverPorSlugAsync(slug, ct);
        }
    }

    public async Task<Guid?> ResolverPorSlugAsync(string slug, CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Tenants
            .Where(t => t.Slug == slug && t.Activo)
            .Select(t => (Guid?)t.Id)
            .SingleOrDefaultAsync(ct);
    }
}
