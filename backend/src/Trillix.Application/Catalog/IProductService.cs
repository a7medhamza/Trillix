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
    Task<Result<CreatedProduct>> CreateAsync(Guid tenantId, ProductCommand command, Guid actorId, CancellationToken ct);
    Task<Result> UpdateAsync(Guid tenantId, Guid id, ProductCommand command, Guid actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct);

    /// <summary>Validates and stores an image; returns the stored file name.</summary>
    Task<Result<string>> AddImageAsync(
        Guid tenantId, Guid id, Stream content, string originalFileName, long sizeBytes, Guid actorId, CancellationToken ct);
}
