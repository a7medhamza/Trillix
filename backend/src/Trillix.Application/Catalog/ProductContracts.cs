namespace Trillix.Application.Catalog;

/// <summary>Create and update. The slug is made from the name on create and then kept, so storefront links stay stable.</summary>
/// <param name="RowVersion">Update only: the version the form was opened with, so a stale form can't overwrite newer stock.</param>
public sealed record ProductCommand(
    string? Name, string? Description, string? Sku, decimal Price, int StockQuantity, bool IsActive, byte[]? RowVersion = null);

public sealed record CreatedProduct(Guid Id, string Name, string Slug, string Sku);

public sealed record ProductImageItem(Guid Id, string FileName, bool IsPrimary, int SortOrder);

/// <summary>A photo as uploaded. Content must be seekable: it is read once to check the file type, then stored.</summary>
public sealed record ImageUpload(Stream Content, string FileName, long Length);

public sealed record ProductListItem(
    Guid Id, string Name, string Slug, string Sku, decimal Price, int StockQuantity,
    bool IsActive, DateTime CreatedAt, List<ProductImageItem> Images);

/// <param name="LastChangedBy">Name of the staff member who last created or changed it; null for the system.</param>
public sealed record ProductDetails(
    Guid Id, string Name, string Slug, string Sku, string? Description, decimal Price, int StockQuantity,
    bool IsActive, List<ProductImageItem> Images, DateTime LastChangedAt, string? LastChangedBy, byte[] RowVersion);
