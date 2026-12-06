namespace Trillix.Application.Catalog;

public sealed record CreateProductCommand(string? Name, string? Description, string? Sku, decimal Price, int StockQuantity);

public sealed record UpdateProductCommand(string? Name, string? Description, string? Sku, string? Slug, bool IsActive, bool IsDeleted);

public sealed record CreatedProduct(Guid Id, string Name, string Slug, string Sku);

public sealed record ProductImageItem(Guid Id, string FileName, bool IsPrimary, int SortOrder);

public sealed record ProductListItem(
    Guid Id, string Name, string Slug, string Sku, decimal Price, int StockQuantity,
    bool IsActive, bool IsDeleted, DateTime CreatedAt, List<ProductImageItem> Images);

public sealed record ProductDetails(
    Guid Id, string Name, string Slug, string Sku, string? Description, decimal Price, int StockQuantity,
    bool IsActive, bool IsDeleted, List<ProductImageItem> Images);
