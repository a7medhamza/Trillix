using Microsoft.EntityFrameworkCore;
using Trillix.Application.Catalog;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class ProductQueries(AppDbContext db) : IProductQueries
{
    public Task<List<ProductListItem>> ListAsync(Guid tenantId, CancellationToken ct) =>
        db.Products
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ProductListItem(
                p.Id, p.Name, p.Slug, p.Sku, p.Price, p.StockQuantity, p.IsActive, p.CreatedAt,
                p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => new ProductImageItem(i.Id, i.FileName, i.IsPrimary, i.SortOrder))
                    .ToList()))
            .ToListAsync(ct);

    public async Task<ProductDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var row = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == id && p.TenantId == tenantId)
            .Select(p => new
            {
                Details = new ProductDetails(
                    p.Id, p.Name, p.Slug, p.Sku, p.Description, p.Price, p.StockQuantity, p.IsActive,
                    p.Images
                        .OrderBy(i => i.SortOrder)
                        .Select(i => new ProductImageItem(i.Id, i.FileName, i.IsPrimary, i.SortOrder))
                        .ToList(),
                    p.UpdatedAt ?? p.CreatedAt,
                    null,
                    p.RowVersion),
                ChangedBy = p.UpdatedBy ?? p.CreatedBy
            })
            .FirstOrDefaultAsync(ct);
        if (row is null) return null;

        // A separate query: IgnoreQueryFilters() applies to a whole query, and would let deleted products through.
        // Deleted staff still show by name: the audit trail outlives them.
        var name = row.ChangedBy is { } staffId
            ? await db.Staff.IgnoreQueryFilters().Where(s => s.Id == staffId).Select(s => s.FullName).FirstOrDefaultAsync(ct)
            : null;
        return row.Details with { LastChangedBy = name };
    }
}
