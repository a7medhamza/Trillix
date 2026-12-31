namespace Trillix.Application.Storefront;

// What shoppers may see of a store: only active stores and their active products.
// Images are file names, served at /media/products/{name}.
public record StoreInfo(string Name, string Slug, string? Logo);

public record StoreProductItem(Guid Id, string Slug, string Name, decimal Price, int StockQuantity, string? Image);

public record StoreProductPage(IReadOnlyList<StoreProductItem> Items, int Total, int Page, int PageSize);

public record StoreProductDetails(
    Guid Id, string Slug, string Name, string? Description, decimal Price, int StockQuantity, IReadOnlyList<string> Images);

/// <summary>Read-side port for the public storefront. Every method returns null when the store is unknown or inactive.</summary>
public interface IStorefrontQueries
{
    Task<StoreInfo?> GetStoreAsync(string storeSlug, CancellationToken ct);
    Task<StoreProductPage?> ListProductsAsync(string storeSlug, string? search, int page, int pageSize, CancellationToken ct);
    Task<StoreProductDetails?> GetProductAsync(string storeSlug, string productSlug, CancellationToken ct);
}
