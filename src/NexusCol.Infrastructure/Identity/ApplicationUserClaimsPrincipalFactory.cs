using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace NexusCol.Infrastructure.Identity;

/// <summary>Agrega el TenantId del usuario como claim en la cookie de sesión, para no tener que consultar la BD en cada request.</summary>
public class ApplicationUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    public override async Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)
    {
        var principal = await base.CreateAsync(user);
        var identity = (ClaimsIdentity)principal.Identity!;

        identity.AddClaim(new Claim(ClaimsPersonalizados.TenantId, user.TenantId?.ToString() ?? string.Empty));
        identity.AddClaim(new Claim("full_name", user.NombreCompleto));

        return principal;
    }
}
