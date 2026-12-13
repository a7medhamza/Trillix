using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class StaffRepository(AppDbContext db) : IStaffRepository
{
    public Task<Staff?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Staff.FirstOrDefaultAsync(s => s.Email == email, ct);

    public Task<bool> AnyAsync(CancellationToken ct) => db.Staff.AnyAsync(ct);

    public void Add(Staff staff) => db.Staff.Add(staff);
}
