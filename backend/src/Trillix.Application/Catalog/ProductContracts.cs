namespace Trillix.Application.Catalog;

/// <summary>Create and update. The slug is made from the name on create and then kept, so storefront links stay stable.</summary>
public sealed record ProductCommand(string? Name, string? Description, string? Sku, decimal Price, int StockQuantity, bool IsActive);

public sealed record CreatedProduct(Guid Id, string Name, string Slug, string Sku);

public sealed record ProductImageItem(Guid Id, string FileName, bool IsPrimary, int SortOrder);

public sealed record ProductListItem(
    Guid Id, string Name, string Slug, string Sku, decimal Price, int StockQuantity,
    bool IsActive, DateTime CreatedAt, List<ProductImageItem> Images);

/// <param name="LastChangedBy">Name of the staff member who last created or changed it; null for the system.</param>
public sealed record ProductDetails(
    Guid Id, string Name, string Slug, string Sku, string? Description, decimal Price, int StockQuantity,
    bool IsActive, List<ProductImageItem> Images, DateTime LastChangedAt, string? LastChangedBy);
