using Trillix.Application.Storefront;

namespace Trillix.Api.Endpoints;

public static class StorefrontEndpoints
{
    public static void MapStorefrontEndpoints(this IEndpointRouteBuilder app)
    {
        // Public: what shoppers see. An unknown or inactive store answers 404, the same as one that never existed.
        var store = app.MapGroup("/api/stores/{storeSlug}").AllowAnonymous();

        store.MapGet("/", async (string storeSlug, IStorefrontService service, CancellationToken ct) =>
            await service.GetStoreAsync(storeSlug, ct) is { } info ? Results.Ok(info) : Results.NotFound());

        store.MapGet("/products", async (string storeSlug, string? search, int? page, int? pageSize,
                IStorefrontService service, CancellationToken ct) =>
            await service.ListProductsAsync(storeSlug, search, page, pageSize, ct) is { } list ? Results.Ok(list) : Results.NotFound());

        store.MapGet("/products/{productSlug}", async (string storeSlug, string productSlug, IStorefrontService service, CancellationToken ct) =>
            await service.GetProductAsync(storeSlug, productSlug, ct) is { } product ? Results.Ok(product) : Results.NotFound());
    }
}
