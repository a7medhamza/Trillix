namespace Trillix.Domain.Catalog;

public interface IProductRepository
{
    /// <summary>Returns the product unless it is soft-deleted.</summary>
    Task<Product?> GetActiveAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the product with its images, including soft-deleted products.</summary>
    Task<Product?> GetWithImagesAsync(Guid id, CancellationToken ct);

    Task<bool> SkuExistsAsync(string sku, Guid? excludeId, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct);

    void Add(Product product);
    void AddImage(ProductImage image);
}
