using Microsoft.EntityFrameworkCore;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class RefreshTokenRepository(AppDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetUnrevokedByHashAsync(string tokenHash, CancellationToken ct) =>
        db.RefreshTokens
            .Include(t => t.Staff)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.RevokedAt == null, ct);

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}
