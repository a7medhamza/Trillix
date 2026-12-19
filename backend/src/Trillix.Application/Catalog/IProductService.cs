using Trillix.Application.Common;

namespace Trillix.Application.Catalog;

/// <summary>
/// A tenant's catalog. tenantId comes from the caller's token, so a store never sees another store's products.
/// actorId is the signed-in staff member, stored in the audit columns.
/// </summary>
public interface IProductService
{
    Task<List<ProductListItem>> ListAsync(Guid tenantId, CancellationToken ct);
    Task<ProductDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);
    Task<Result<CreatedProduct>> CreateAsync(
        Guid tenantId, ProductCommand command, IReadOnlyList<ImageUpload> images, Guid actorId, CancellationToken ct);
    Task<Result> UpdateAsync(Guid tenantId, Guid id, ProductCommand command, Guid actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct);

    // Photos: each call returns the product's photos as they are afterwards.
    Task<Result<List<ProductImageItem>>> AddImagesAsync(
        Guid tenantId, Guid id, IReadOnlyList<ImageUpload> images, Guid actorId, CancellationToken ct);
    Task<Result<List<ProductImageItem>>> DeleteImageAsync(Guid tenantId, Guid id, Guid imageId, Guid actorId, CancellationToken ct);
    Task<Result<List<ProductImageItem>>> SetPrimaryImageAsync(Guid tenantId, Guid id, Guid imageId, Guid actorId, CancellationToken ct);
}
