namespace Trillix.Domain.Catalog;

/// <summary>Every lookup takes the tenant: a store only ever sees its own products.</summary>
public interface IProductRepository
{
    /// <summary>Returns the tenant's product unless it is soft-deleted.</summary>
    Task<Product?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);

    /// <summary>Returns the tenant's product with its images unless it is soft-deleted.</summary>
    Task<Product?> GetWithImagesAsync(Guid tenantId, Guid id, CancellationToken ct);

    /// <summary>Include soft-deleted products: the database keeps SKU and slug unique per tenant across them.</summary>
    Task<bool> SkuExistsAsync(Guid tenantId, string sku, Guid? excludeId, CancellationToken ct);
    Task<bool> SlugExistsAsync(Guid tenantId, string slug, Guid? excludeId, CancellationToken ct);

    void Add(Product product);

    /// <summary>Soft-deletes the product when changes are saved.</summary>
    void Remove(Product product);
    void AddImage(ProductImage image);

    /// <summary>Soft-deletes the image when changes are saved.</summary>
    void RemoveImage(ProductImage image);

    /// <summary>Locks the product row until the transaction ends, so two photo changes can't both pass the same count check.</summary>
    Task LockAsync(Guid id, CancellationToken ct);
}
