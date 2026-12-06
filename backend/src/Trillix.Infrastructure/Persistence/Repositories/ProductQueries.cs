using Microsoft.EntityFrameworkCore;
using Trillix.Application.Catalog;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class ProductQueries(AppDbContext db) : IProductQueries
{
    public Task<List<ProductListItem>> ListAsync(CancellationToken ct) =>
        db.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ProductListItem(
                p.Id, p.Name, p.Slug, p.Sku, p.Price, p.StockQuantity, p.IsActive, p.IsDeleted, p.CreatedAt,
                p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => new ProductImageItem(i.Id, i.FileName, i.IsPrimary, i.SortOrder))
                    .ToList()))
            .ToListAsync(ct);

    public Task<ProductDetails?> GetAsync(Guid id, CancellationToken ct) =>
        db.Products
            .AsNoTracking()
            .Where(p => p.Id == id && !p.IsDeleted)
            .Select(p => new ProductDetails(
                p.Id, p.Name, p.Slug, p.Sku, p.Description, p.Price, p.StockQuantity, p.IsActive, p.IsDeleted,
                p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => new ProductImageItem(i.Id, i.FileName, i.IsPrimary, i.SortOrder))
                    .ToList()))
            .FirstOrDefaultAsync(ct);
}
