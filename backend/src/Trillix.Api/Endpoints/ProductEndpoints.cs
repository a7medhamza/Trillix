using System.ComponentModel.DataAnnotations;
using Trillix.Application.Catalog;
using Trillix.Application.Common;

namespace Trillix.Api.Endpoints;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/products").RequireAuthorization("Admin");

        admin.MapGet("/", async (IProductService products, CancellationToken ct) =>
            Results.Ok(await products.ListAsync(ct)));

        admin.MapGet("/{id:guid}", async (Guid id, IProductService products, CancellationToken ct) =>
            await products.GetAsync(id, ct) is { } product ? Results.Ok(product) : Results.NotFound());

        admin.MapPost("/", async (CreateProductRequest body, IProductService products, CancellationToken ct) =>
        {
            var result = await products.CreateAsync(
                new CreateProductCommand(body.Name, body.Description, body.Sku, body.Price, body.StockQuantity), ct);
            return result.Status == ResultStatus.Ok
                ? Results.Created($"/api/admin/products/{result.Value!.Id}", result.Value)
                : result.ToProblem();
        });

        admin.MapPut("/{id:guid}", async (Guid id, UpdateProductRequest body, IProductService products, CancellationToken ct) =>
            (await products.UpdateAsync(id,
                new UpdateProductCommand(body.Name, body.Description, body.Sku, body.Slug, body.IsActive, body.IsDeleted),
                ct)).ToNoContent());

        admin.MapPatch("/{id:guid}/inventory", async (Guid id, UpdateInventoryRequest body, IProductService products, CancellationToken ct) =>
            (await products.UpdateInventoryAsync(id, body.Price, body.StockQuantity, ct)).ToNoContent());

        admin.MapDelete("/{id:guid}", async (Guid id, IProductService products, CancellationToken ct) =>
            (await products.DeleteAsync(id, ct)).ToNoContent());

        admin.MapPost("/{id:guid}/images", async (Guid id, IFormFile file, IProductService products, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            var result = await products.AddImageAsync(id, stream, file.FileName, file.Length, ct);
            if (result.Status != ResultStatus.Ok) return result.ToProblem();

            var url = $"/media/products/{result.Value}";
            return Results.Created(url, new { url });
        }).DisableAntiforgery();
    }
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
// Lengths match the database columns; business rules (required, not negative) stay in ProductService.
public sealed record CreateProductRequest(
    [StringLength(200)] string? Name, string? Description, [StringLength(50)] string? Sku, decimal Price, int StockQuantity);

public sealed record UpdateProductRequest(
    [StringLength(200)] string? Name, string? Description, [StringLength(50)] string? Sku, [StringLength(200)] string? Slug,
    bool IsActive, bool IsDeleted);

public sealed record UpdateInventoryRequest(decimal Price, int StockQuantity);
