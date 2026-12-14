using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Trillix.Application.Common;
using Trillix.Application.Identity;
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

        // Impersonation: tokens that let the SuperAdmin work inside the tenant. Actions stay recorded under his own id.
        platform.MapPost("/{id:guid}/enter", async (Guid id, ClaimsPrincipal user, IAdminAuthService auth, CancellationToken ct) =>
            await auth.EnterTenantAsync(StaffId(user), id, ct) is { } tokens
                ? Results.Ok(tokens)
                : Results.Problem("Tenant not found.", statusCode: StatusCodes.Status404NotFound));

        // The tenant the caller's token works in.
        app.MapGet("/api/tenant", async (ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
                await tenants.GetAsync(Guid.Parse(user.FindFirstValue(TrillixClaims.TenantId)!), ct) is { } tenant
                    ? Results.Ok(tenant)
                    : Results.Problem("Tenant not found.", statusCode: StatusCodes.Status404NotFound))
            .RequireAuthorization("Tenant");

        // Staff of the tenant in the caller's token: its own admins, or a SuperAdmin who entered it.
        var staff = app.MapGroup("/api/tenant/staff").RequireAuthorization("Tenant");

        staff.MapGet("/", async (ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(TenantId(user), ct)));

        staff.MapPost("/", async (StaffRequest body, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(TenantId(user), body.ToCommand(), StaffId(user), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/tenant/staff/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        });

        staff.MapPut("/{id:guid}", async (Guid id, StaffRequest body, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            (await service.UpdateAsync(TenantId(user), id, body.ToCommand(), StaffId(user), ct)).ToNoContent());

        staff.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            (await service.DeleteAsync(TenantId(user), id, StaffId(user), ct)).ToNoContent());
    }

    private static Guid TenantId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(TrillixClaims.TenantId)!);

    // The JWT "sub" claim holds the staff id; the bearer handler maps it to NameIdentifier.
    private static Guid StaffId(ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")!);
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
/// <param name="Password">Required when creating; on update, empty keeps the current password.</param>
public sealed record StaffRequest(
    [StringLength(200)] string? FullName,
    [StringLength(256)] string? Email,
    [StringLength(256)] string? Password,
    bool IsActive = true)
{
    public StaffCommand ToCommand() => new(FullName, Email, Password, IsActive);
}
