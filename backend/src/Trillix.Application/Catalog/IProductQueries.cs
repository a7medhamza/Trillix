namespace Trillix.Application.Catalog;

/// <summary>Read-side port: returns projections straight from storage, without loading entities.</summary>
public interface IProductQueries
{
    Task<List<ProductListItem>> ListAsync(CancellationToken ct);
    Task<ProductDetails?> GetAsync(Guid id, CancellationToken ct);
}
