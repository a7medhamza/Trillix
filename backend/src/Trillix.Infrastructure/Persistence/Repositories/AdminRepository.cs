using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class AdminRepository(AppDbContext db) : IAdminRepository
{
    public Task<Admin?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Admins.FirstOrDefaultAsync(a => a.Email == email, ct);

    public Task<bool> AnyAsync(CancellationToken ct) => db.Admins.AnyAsync(ct);

    public void Add(Admin admin) => db.Admins.Add(admin);
}
