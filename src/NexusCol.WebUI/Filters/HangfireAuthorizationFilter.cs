using Hangfire.Dashboard;
using NexusCol.Domain.Common;

namespace NexusCol.WebUI.Filters;

/// <summary>Restringe /hangfire (panel de jobs, incluye el de recordatorios) a Admin/SuperAdmin.</summary>
public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true &&
               (httpContext.User.IsInRole(AppRoles.SuperAdmin) || httpContext.User.IsInRole(AppRoles.Admin));
    }
}
