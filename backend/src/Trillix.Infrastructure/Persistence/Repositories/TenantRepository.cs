using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Tenancy;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class TenantRepository(AppDbContext db) : ITenantRepository
{
    public Task<List<Tenant>> ListAsync(CancellationToken ct) =>
        db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);

    public Task<Tenant?> GetAsync(Guid id, CancellationToken ct) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Tenant?> GetBySlugAsync(string slug, CancellationToken ct) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Slug == slug, ct);

    public Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct) =>
        db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Slug == slug && (!excludeId.HasValue || t.Id != excludeId), ct);

    public void Add(Tenant tenant) => db.Tenants.Add(tenant);

    public void Remove(Tenant tenant) => db.Tenants.Remove(tenant);
}
