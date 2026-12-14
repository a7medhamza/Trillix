namespace Trillix.Domain.Tenancy;

public interface ITenantRepository
{
    /// <summary>Non-deleted tenants, ordered by name.</summary>
    Task<List<Tenant>> ListAsync(CancellationToken ct);

    /// <summary>Returns the tenant unless it is soft-deleted.</summary>
    Task<Tenant?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the tenant with this slug unless it is soft-deleted.</summary>
    Task<Tenant?> GetBySlugAsync(string slug, CancellationToken ct);

    /// <summary>Includes soft-deleted tenants: a slug (subdomain) is never reused.</summary>
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct);

    void Add(Tenant tenant);

    /// <summary>Soft-deletes the tenant when changes are saved.</summary>
    void Remove(Tenant tenant);
}
