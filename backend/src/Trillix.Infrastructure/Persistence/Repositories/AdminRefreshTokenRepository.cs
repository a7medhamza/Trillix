using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class AdminRefreshTokenRepository(AppDbContext db) : IAdminRefreshTokenRepository
{
    public Task<AdminRefreshToken?> GetUnrevokedByHashAsync(string tokenHash, CancellationToken ct) =>
        db.AdminRefreshTokens
            .Include(t => t.Admin)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.RevokedAt == null, ct);

    public void Add(AdminRefreshToken token) => db.AdminRefreshTokens.Add(token);
}
