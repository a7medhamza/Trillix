using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Catalog;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class ProductRepository(AppDbContext db) : IProductRepository
{
    public Task<Product?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        db.Products.FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct);

    public Task<Product?> GetWithImagesAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct);

    public Task<bool> SkuExistsAsync(Guid tenantId, string sku, Guid? excludeId, CancellationToken ct) =>
        db.Products.IgnoreQueryFilters().AnyAsync(p =>
            p.TenantId == tenantId && p.Sku == sku && (!excludeId.HasValue || p.Id != excludeId), ct);

    public Task<bool> SlugExistsAsync(Guid tenantId, string slug, Guid? excludeId, CancellationToken ct) =>
        db.Products.IgnoreQueryFilters().AnyAsync(p =>
            p.TenantId == tenantId && p.Slug == slug && (!excludeId.HasValue || p.Id != excludeId), ct);

    public void Add(Product product) => db.Products.Add(product);

    public void Remove(Product product) => db.Products.Remove(product);

    // Added through the DbSet, not product.Images: a child with a preset Guid key found through
    // a navigation would be treated as an existing row and updated instead of inserted.
    public void AddImage(ProductImage image) => db.ProductImages.Add(image);

    public void RemoveImage(ProductImage image) => db.ProductImages.Remove(image);

    public Task LockAsync(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT 1 FROM [Products] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}", ct);
}
