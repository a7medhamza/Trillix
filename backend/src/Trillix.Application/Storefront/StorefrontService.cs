namespace Trillix.Application.Storefront;

public interface IStorefrontService
{
    Task<StoreInfo?> GetStoreAsync(string storeSlug, CancellationToken ct);
    Task<StoreProductPage?> ListProductsAsync(string storeSlug, string? search, int? page, int? pageSize, CancellationToken ct);
    Task<StoreProductDetails?> GetProductAsync(string storeSlug, string productSlug, CancellationToken ct);
}

/// <summary>The public catalog of a store. No login: anyone can read it.</summary>
public class StorefrontService(IStorefrontQueries queries) : IStorefrontService
{
    public const int DefaultPageSize = 24;
    public const int MaxPageSize = 100;

    public Task<StoreInfo?> GetStoreAsync(string storeSlug, CancellationToken ct) => queries.GetStoreAsync(storeSlug, ct);

    // Out-of-range paging is corrected rather than refused: page 0 → 1, pageSize 500 → 100.
    public Task<StoreProductPage?> ListProductsAsync(string storeSlug, string? search, int? page, int? pageSize, CancellationToken ct) =>
        queries.ListProductsAsync(
            storeSlug,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Math.Max(page ?? 1, 1),
            Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize),
            ct);

    public Task<StoreProductDetails?> GetProductAsync(string storeSlug, string productSlug, CancellationToken ct) =>
        queries.GetProductAsync(storeSlug, productSlug, ct);
}
