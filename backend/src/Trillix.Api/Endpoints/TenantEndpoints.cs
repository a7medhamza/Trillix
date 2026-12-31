using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Trillix.Application.Catalog;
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
            var result = await tenants.CreateAsync(body, user.StaffId(), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/platform/tenants/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        });

        platform.MapPut("/{id:guid}", async (Guid id, TenantCommand body, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
            (await tenants.UpdateAsync(id, body, user.StaffId(), ct)).ToNoContent());

        platform.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
            (await tenants.DeleteAsync(id, user.StaffId(), ct)).ToNoContent());

        platform.MapPut("/{id:guid}/logo", async (Guid id, IFormFile image, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
        {
            await using var content = image.OpenReadStream();
            return (await tenants.SetLogoAsync(id, new ImageUpload(content, image.FileName, image.Length), user.StaffId(), ct)).ToNoContent();
        }).DisableAntiforgery();   // signed in by a header, not a cookie

        platform.MapDelete("/{id:guid}/logo", async (Guid id, ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
            (await tenants.RemoveLogoAsync(id, user.StaffId(), ct)).ToNoContent());

        // Impersonation: tokens that let the SuperAdmin work inside the tenant. Actions stay recorded under his own id.
        platform.MapPost("/{id:guid}/enter", async (Guid id, ClaimsPrincipal user, IAdminAuthService auth, CancellationToken ct) =>
            await auth.EnterTenantAsync(user.StaffId(), id, ct) is { } tokens
                ? Results.Ok(tokens)
                : Results.Problem("Tenant not found.", statusCode: StatusCodes.Status404NotFound));

        // The tenant the caller's token works in.
        app.MapGet("/api/tenant", async (ClaimsPrincipal user, ITenantService tenants, CancellationToken ct) =>
                await tenants.GetAsync(user.TenantId(), ct) is { } tenant
                    ? Results.Ok(tenant)
                    : Results.Problem("Tenant not found.", statusCode: StatusCodes.Status404NotFound))
            .RequireAuthorization("Tenant");

        // Staff of the tenant in the caller's token: its own admins, or a SuperAdmin who entered it.
        var staff = app.MapGroup("/api/tenant/staff").RequireAuthorization("Tenant");

        staff.MapGet("/", async (ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(user.TenantId(), ct)));

        staff.MapPost("/", async (StaffRequest body, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(user.TenantId(), body.ToCommand(), user.StaffId(), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/tenant/staff/{result.Value!.Staff.Id}", result.Value)
                : result.ToProblem();
        });

        staff.MapPost("/{id:guid}/invite", async (Guid id, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            (await service.ResendInviteAsync(user.TenantId(), id, user.StaffId(), ct)).ToOk());

        staff.MapPut("/{id:guid}", async (Guid id, StaffRequest body, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            (await service.UpdateAsync(user.TenantId(), id, body.ToCommand(), user.StaffId(), ct)).ToNoContent());

        staff.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, IStaffService service, CancellationToken ct) =>
            (await service.DeleteAsync(user.TenantId(), id, user.StaffId(), ct)).ToNoContent());
    }
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
/// <param name="Password">Only on update, where empty keeps the current one: new staff choose theirs from the emailed link.</param>
/// <param name="IsActive">Only on update: new staff are always active.</param>
public sealed record StaffRequest(
    [StringLength(200)] string? FullName,
    [StringLength(256)] string? Email,
    [StringLength(256)] string? Password,
    bool IsActive = true)
{
    public StaffCommand ToCommand() => new(FullName, Email, Password, IsActive);
}
