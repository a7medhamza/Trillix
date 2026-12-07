using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public class AdminAuthService(
    IStaffRepository staffMembers,
    IPasswordService passwords,
    IJwtAccessTokenService accessTokens,
    IRefreshTokenService refreshTokens) : IAdminAuthService
{
    public async Task<AuthTokens?> LoginAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || string.IsNullOrEmpty(password))
            return null;

        var staff = await staffMembers.GetByEmailAsync(normalized, ct);
        if (staff is null || !staff.IsActive || !passwords.Verify(password, staff.PasswordHash))
            return null;

        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(staff);
        var refreshToken = await refreshTokens.IssueAsync(staff, ct);
        return new AuthTokens(accessToken, refreshToken, expiresIn);
    }

    public async Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var rotated = await refreshTokens.RotateAsync(refreshToken, ct);
        if (rotated is null)
            return null;

        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(rotated.Value.Staff);
        return new AuthTokens(accessToken, rotated.Value.NewRefreshToken, expiresIn);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
            await refreshTokens.RevokeAsync(refreshToken, ct);
    }
}
