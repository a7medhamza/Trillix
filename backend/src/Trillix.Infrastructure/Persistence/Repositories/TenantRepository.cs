using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Tenancy;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class TenantRepository(AppDbContext db) : ITenantRepository
{
    public Task<List<Tenant>> ListAsync(CancellationToken ct) =>
        db.Tenants.AsNoTracking().Where(t => !t.IsDeleted).OrderBy(t => t.Name).ToListAsync(ct);

    public Task<Tenant?> GetAsync(Guid id, CancellationToken ct) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct) =>
        db.Tenants.AnyAsync(t => t.Slug == slug && (!excludeId.HasValue || t.Id != excludeId), ct);

    public void Add(Tenant tenant) => db.Tenants.Add(tenant);
}
