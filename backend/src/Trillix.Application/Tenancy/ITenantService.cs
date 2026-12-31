using Trillix.Application.Catalog;
using Trillix.Application.Common;

namespace Trillix.Application.Tenancy;

/// <summary>Tenant management for the SuperAdmin. actorId is the signed-in staff member, stored in the audit columns.</summary>
public interface ITenantService
{
    Task<List<TenantItem>> ListAsync(CancellationToken ct);
    Task<TenantItem?> GetAsync(Guid id, CancellationToken ct);
    Task<Result<TenantItem>> CreateAsync(TenantCommand command, Guid actorId, CancellationToken ct);
    Task<Result> UpdateAsync(Guid id, TenantCommand command, Guid actorId, CancellationToken ct);
    /// <summary>Sets or replaces the logo that its shop and administration show.</summary>
    Task<Result> SetLogoAsync(Guid id, ImageUpload image, Guid actorId, CancellationToken ct);
    Task<Result> RemoveLogoAsync(Guid id, Guid actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid id, Guid actorId, CancellationToken ct);
}
