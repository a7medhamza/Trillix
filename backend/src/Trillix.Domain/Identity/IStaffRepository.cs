namespace Trillix.Domain.Identity;

public interface IStaffRepository
{
    Task<Staff?> GetAsync(Guid id, CancellationToken ct);
    Task<Staff?> GetByEmailAsync(string email, CancellationToken ct);
    Task<Staff?> GetByActivationHashAsync(string tokenHash, CancellationToken ct);
    Task<bool> AnyAsync(CancellationToken ct);

    /// <summary>The tenant's staff, ordered by name, without soft-deleted ones.</summary>
    Task<List<Staff>> ListByTenantAsync(Guid tenantId, CancellationToken ct);

    /// <summary>Includes soft-deleted staff: the email column is unique across all rows.</summary>
    Task<bool> EmailExistsAsync(string email, Guid? excludeId, CancellationToken ct);

    void Add(Staff staff);

    /// <summary>Soft-deletes the staff member when changes are saved.</summary>
    void Remove(Staff staff);
}
