using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Trillix.Application.Catalog;
using Microsoft.AspNetCore.Mvc;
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

        // A form post: the fields and at least one photo arrive together, so no product exists without a photo.
        products.MapPost("/", async ([FromForm] NewProductForm body, IFormFileCollection images, ClaimsPrincipal user,
            IProductService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(user.TenantId(), body.ToCommand(), Uploads(images), user.StaffId(), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/tenant/products/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        }).DisableAntiforgery().WithMetadata(UploadLimit);

        products.MapPut("/{id:guid}", async (Guid id, ProductRequest body, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            (await service.UpdateAsync(user.TenantId(), id, body.ToCommand(), user.StaffId(), ct)).ToNoContent());

        products.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, IProductService service, CancellationToken ct) =>
            (await service.DeleteAsync(user.TenantId(), id, user.StaffId(), ct)).ToNoContent());

        // Photos. Each answers with the product's photos as they are afterwards. The forms are bearer-token
        // API calls, not cookie posts, so there is no cross-site form post to guard against: no antiforgery.
        products.MapPost("/{id:guid}/images", async (Guid id, IFormFileCollection images, ClaimsPrincipal user,
                IProductService service, CancellationToken ct) =>
            (await service.AddImagesAsync(user.TenantId(), id, Uploads(images), user.StaffId(), ct)).ToOk())
            .DisableAntiforgery().WithMetadata(UploadLimit);

        products.MapDelete("/{id:guid}/images/{imageId:guid}", async (Guid id, Guid imageId, ClaimsPrincipal user,
                IProductService service, CancellationToken ct) =>
            (await service.DeleteImageAsync(user.TenantId(), id, imageId, user.StaffId(), ct)).ToOk());

        // Makes this photo the main one, shown first to shoppers.
        products.MapPut("/{id:guid}/images/{imageId:guid}/primary", async (Guid id, Guid imageId, ClaimsPrincipal user,
                IProductService service, CancellationToken ct) =>
            (await service.SetPrimaryImageAsync(user.TenantId(), id, imageId, user.StaffId(), ct)).ToOk());
    }

    // Up to a full set of photos in one request (Kestrel's default cap is 30 MB).
    private static readonly RequestSizeLimitAttribute UploadLimit =
        new(ProductService.MaxImagesPerProduct * ProductService.MaxImageBytes + 1024 * 1024);

    private static List<ImageUpload> Uploads(IFormFileCollection files) =>
        files.Select(f => new ImageUpload(f.OpenReadStream(), f.FileName, f.Length)).ToList();
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
// Lengths match the database columns; business rules (required, not negative) stay in ProductService.
public sealed record ProductRequest(
    [StringLength(200)] string? Name,
    [StringLength(4000)] string? Description,
    [StringLength(50)] string? Sku,
    decimal Price,
    int StockQuantity,
    bool IsActive = true,
    byte[]? RowVersion = null)
{
    public ProductCommand ToCommand() => new(Name, Description, Sku, Price, StockQuantity, IsActive, RowVersion);
}

/// <summary>Create: the same fields as <see cref="ProductRequest"/>, sent as a form next to the photos.</summary>
// Properties, not constructor parameters: form binding answers a bare 400 when any constructor parameter is missing.
public sealed record NewProductForm
{
    [StringLength(200)] public string? Name { get; init; }
    [StringLength(4000)] public string? Description { get; init; }
    [StringLength(50)] public string? Sku { get; init; }
    public required decimal Price { get; init; }
    public required int StockQuantity { get; init; }
    public bool? IsActive { get; init; }   // nullable: form binding turns a missing bool into false, whatever its default

    public ProductCommand ToCommand() => new(Name, Description, Sku, Price, StockQuantity, IsActive ?? true);
}
