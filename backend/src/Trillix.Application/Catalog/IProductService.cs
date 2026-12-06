using Trillix.Application.Common;

namespace Trillix.Application.Catalog;

public interface IProductService
{
    Task<List<ProductListItem>> ListAsync(CancellationToken ct);
    Task<ProductDetails?> GetAsync(Guid id, CancellationToken ct);
    Task<Result<CreatedProduct>> CreateAsync(CreateProductCommand command, CancellationToken ct);
    Task<Result> UpdateAsync(Guid id, UpdateProductCommand command, CancellationToken ct);
    Task<Result> UpdateInventoryAsync(Guid id, decimal price, int stockQuantity, CancellationToken ct);
    Task<Result> DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>Validates and stores an image; returns the stored file name.</summary>
    Task<Result<string>> AddImageAsync(Guid id, Stream content, string originalFileName, long sizeBytes, CancellationToken ct);
}
