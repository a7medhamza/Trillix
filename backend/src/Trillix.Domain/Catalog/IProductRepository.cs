namespace Trillix.Domain.Catalog;

public interface IProductRepository
{
    /// <summary>Returns the product unless it is soft-deleted.</summary>
    Task<Product?> GetActiveAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the product with its images unless it is soft-deleted.</summary>
    Task<Product?> GetWithImagesAsync(Guid id, CancellationToken ct);

    /// <summary>Include soft-deleted products: the database keeps SKU and slug unique across them.</summary>
    Task<bool> SkuExistsAsync(string sku, Guid? excludeId, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct);

    void Add(Product product);

    /// <summary>Soft-deletes the product when changes are saved.</summary>
    void Remove(Product product);
    void AddImage(ProductImage image);
}
