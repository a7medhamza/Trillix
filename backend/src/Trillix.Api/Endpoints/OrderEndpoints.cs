using System.Security.Claims;
using Trillix.Application.Ordering;

namespace Trillix.Api.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        // The orders of the tenant in the caller's token: its own staff, or a SuperAdmin who entered it.
        var orders = app.MapGroup("/api/tenant/orders").RequireAuthorization("Tenant");

        orders.MapGet("/", async (ClaimsPrincipal user, IOrderService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(user.TenantId(), ct)));

        orders.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, IOrderService service, CancellationToken ct) =>
            await service.GetAsync(user.TenantId(), id, ct) is { } order ? Results.Ok(order) : Results.NotFound());

        orders.MapPut("/{id:guid}/status", async (Guid id, ChangeOrderStatusCommand body, ClaimsPrincipal user, IOrderService service, CancellationToken ct) =>
            (await service.ChangeStatusAsync(user.TenantId(), id, body, user.StaffId(), ct)).ToNoContent());
    }
}
