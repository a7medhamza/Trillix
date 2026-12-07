namespace Trillix.Domain.Identity;

public interface IRefreshTokenRepository
{
    /// <summary>Returns the non-revoked token with this hash, with its staff member loaded.</summary>
    Task<RefreshToken?> GetUnrevokedByHashAsync(string tokenHash, CancellationToken ct);
    void Add(RefreshToken token);
}
