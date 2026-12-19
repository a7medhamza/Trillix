using System.Security.Claims;
using Trillix.Application.Dashboard;

namespace Trillix.Api.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        // Read-only figures for the tenant in the caller's token; no rules to apply, so the query is called directly.
        app.MapGet("/api/tenant/dashboard", async (ClaimsPrincipal user, IDashboardQueries queries, CancellationToken ct) =>
                Results.Ok(await queries.GetAsync(user.TenantId(), DateTime.UtcNow, ct)))
            .RequireAuthorization("Tenant");
    }
}
