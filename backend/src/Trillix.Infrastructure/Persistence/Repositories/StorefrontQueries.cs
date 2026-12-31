using Microsoft.EntityFrameworkCore;
using Trillix.Application.Storefront;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class StorefrontQueries(AppDbContext db) : IStorefrontQueries
{
    // Soft-deleted rows are already hidden by the global query filter.
    private IQueryable<Guid> ActiveStore(string slug) =>
        db.Tenants.Where(t => t.Slug == slug && t.IsActive).Select(t => t.Id);

    public Task<StoreInfo?> GetStoreAsync(string storeSlug, CancellationToken ct) =>
        db.Tenants.AsNoTracking()
            .Where(t => t.Slug == storeSlug && t.IsActive)
            .Select(t => new StoreInfo(t.Name, t.Slug, t.Logo))
            .FirstOrDefaultAsync(ct);

    public async Task<StoreProductPage?> ListProductsAsync(string storeSlug, string? search, int page, int pageSize, CancellationToken ct)
    {
        var storeId = await ActiveStore(storeSlug).Cast<Guid?>().FirstOrDefaultAsync(ct);
        if (storeId is null) return null;

        var products = db.Products.AsNoTracking().Where(p => p.TenantId == storeId && p.IsActive);
        if (search is not null) products = products.Where(p => p.Name.Contains(search));

        var total = await products.CountAsync(ct);
        var items = await products
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)   // newest first; Id keeps pages stable
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new StoreProductItem(
                p.Id, p.Slug, p.Name, p.Price, p.StockQuantity,
                p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.FileName).FirstOrDefault()))
            .ToListAsync(ct);
        return new StoreProductPage(items, total, page, pageSize);
    }

    public Task<StoreProductDetails?> GetProductAsync(string storeSlug, string productSlug, CancellationToken ct) =>
        db.Products.AsNoTracking()
            .Where(p => p.Slug == productSlug && p.IsActive && ActiveStore(storeSlug).Contains(p.TenantId))
            .Select(p => new StoreProductDetails(
                p.Id, p.Slug, p.Name, p.Description, p.Price, p.StockQuantity,
                p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.FileName).ToList()))
            .FirstOrDefaultAsync(ct);
}
