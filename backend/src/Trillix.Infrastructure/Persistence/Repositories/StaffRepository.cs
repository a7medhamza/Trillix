using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class StaffRepository(AppDbContext db) : IStaffRepository
{
    public Task<Staff?> GetAsync(Guid id, CancellationToken ct) =>
        db.Staff.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Staff?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Staff.FirstOrDefaultAsync(s => s.Email == email, ct);

    public Task<Staff?> GetByActivationHashAsync(string tokenHash, CancellationToken ct) =>
        db.Staff.FirstOrDefaultAsync(s => s.ActivationTokenHash == tokenHash, ct);

    public Task<bool> AnyAsync(CancellationToken ct) => db.Staff.AnyAsync(ct);

    public Task<List<Staff>> ListByTenantAsync(Guid tenantId, CancellationToken ct) =>
        db.Staff.Where(s => s.TenantId == tenantId).OrderBy(s => s.FullName).ToListAsync(ct);

    public Task<bool> EmailExistsAsync(string email, Guid? excludeId, CancellationToken ct) =>
        db.Staff.IgnoreQueryFilters().AnyAsync(s => s.Email == email && (!excludeId.HasValue || s.Id != excludeId), ct);

    public void Add(Staff staff) => db.Staff.Add(staff);

    public void Remove(Staff staff) => db.Staff.Remove(staff);
}
