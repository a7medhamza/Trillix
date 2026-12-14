using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Trillix.Application.Catalog;
using Trillix.Application.Common;

namespace Trillix.Api.Endpoints;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        // The catalog of the tenant in the caller's token: its own staff, or a SuperAdmin who entered it.
        var products = app.MapGroup("/api/tenant/products").RequireAuthorization("Tenant");

        products.MapGet("/", async (ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(user.TenantId(), ct)));

        products.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            await service.GetAsync(user.TenantId(), id, ct) is { } product ? Results.Ok(product) : Results.NotFound());

        products.MapPost("/", async (ProductRequest body, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(user.TenantId(), body.ToCommand(), user.StaffId(), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/tenant/products/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        });

        products.MapPut("/{id:guid}", async (Guid id, ProductRequest body, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            (await service.UpdateAsync(user.TenantId(), id, body.ToCommand(), user.StaffId(), ct)).ToNoContent());

        products.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            (await service.DeleteAsync(user.TenantId(), id, user.StaffId(), ct)).ToNoContent());

        products.MapPost("/{id:guid}/images", async (Guid id, IFormFile file, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            var result = await service.AddImageAsync(user.TenantId(), id, stream, file.FileName, file.Length, user.StaffId(), ct);
            if (result.Status != ResultStatus.Ok) return result.ToProblem();

            var url = $"/media/products/{result.Value}";
            return Results.Created(url, new { url });
        }).DisableAntiforgery();   // bearer-token API: no cookies, so no cross-site form posts to guard against
    }
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
// Lengths match the database columns; business rules (required, not negative) stay in ProductService.
public sealed record ProductRequest(
    [StringLength(200)] string? Name,
    [StringLength(4000)] string? Description,
    [StringLength(50)] string? Sku,
    decimal Price,
    int StockQuantity,
    bool IsActive = true)
{
    public ProductCommand ToCommand() => new(Name, Description, Sku, Price, StockQuantity, IsActive);
}
