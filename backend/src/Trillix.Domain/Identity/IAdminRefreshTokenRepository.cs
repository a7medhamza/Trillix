namespace Trillix.Domain.Identity;

public interface IAdminRefreshTokenRepository
{
    /// <summary>Returns the non-revoked token with this hash, with its admin loaded.</summary>
    Task<AdminRefreshToken?> GetUnrevokedByHashAsync(string tokenHash, CancellationToken ct);
    void Add(AdminRefreshToken token);
}
