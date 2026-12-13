using System.Security.Claims;
using Trillix.Application.Common;
using Trillix.Application.Tenancy;

namespace Trillix.Api.Endpoints;

public static class TenantEndpoints
{
    public static void MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var platform = app.MapGroup("/api/platform/tenants").RequireAuthorization("SuperAdmin");

        platform.MapGet("/", async (ITenantService tenants, CancellationToken ct) =>
            Results.Ok(await tenants.ListAsync(ct)));

        platform.MapPost("/", async (TenantCommand body, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
        {
            var result = await tenants.CreateAsync(body, StaffId(user), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/platform/tenants/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        });

        platform.MapPut("/{id:guid}", async (Guid id, TenantCommand body, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
            (await tenants.UpdateAsync(id, body, StaffId(user), ct)).ToNoContent());

        platform.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
            (await tenants.DeleteAsync(id, StaffId(user), ct)).ToNoContent());
    }

    // The JWT "sub" claim holds the staff id; the bearer handler maps it to NameIdentifier.
    private static Guid StaffId(ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")!);
}
