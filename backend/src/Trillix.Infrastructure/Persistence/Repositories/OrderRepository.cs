using Microsoft.EntityFrameworkCore;
using Trillix.Application.Ordering;
using Trillix.Domain.Catalog;
using Trillix.Domain.Ordering;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class OrderRepository(AppDbContext db) : IOrderRepository
{
    /// <summary>The SQL error raised when the store lock is not granted in time; the API answers 503.</summary>
    public const int StoreLockTimeout = 50001;

    public Task<Guid?> GetActiveStoreIdAsync(string storeSlug, CancellationToken ct) =>
        db.Tenants.Where(t => t.Slug == storeSlug && t.IsActive).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct);

    public async Task LockStoreAsync(Guid tenantId, CancellationToken ct)
    {
        // An app lock held until commit or rollback; other stores are not blocked.
        var resource = $"trillix-order:{tenantId}";
        await db.Database.ExecuteSqlAsync($"""
            DECLARE @r int;
            EXEC @r = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @r < 0 THROW {StoreLockTimeout}, 'Timed out waiting for the store order lock.', 1;
            """, ct);
    }

    // Raw SQL skips the soft-delete filter on purpose: deleted orders keep their numbers.
    public Task<int> NextNumberAsync(Guid tenantId, CancellationToken ct) =>
        db.Database
            .SqlQuery<int>($"SELECT ISNULL(MAX([Number]), 0) + 1 AS [Value] FROM [Orders] WHERE [TenantId] = {tenantId}")
            .SingleAsync(ct);

    public Task<List<Product>> GetProductsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        db.Products.Where(p => p.TenantId == tenantId && ids.Contains(p.Id)).ToListAsync(ct);

    public Task<Order?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id && o.TenantId == tenantId, ct);

    public Task<bool> TrackingHashExistsAsync(Guid tenantId, string hash, CancellationToken ct) =>
        db.Orders.AnyAsync(o => o.TrackingTokenHash == hash && o.TenantId == tenantId, ct);

    public Task<Order?> GetByTrackingHashAsync(Guid tenantId, string hash, CancellationToken ct) =>
        db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.TrackingTokenHash == hash && o.TenantId == tenantId, ct);

    public void Add(Order order) => db.Orders.Add(order);
}
