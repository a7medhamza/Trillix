using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public class AdminAuthService(
    IAdminRepository admins,
    IPasswordService passwords,
    IJwtAccessTokenService accessTokens,
    IRefreshTokenService refreshTokens) : IAdminAuthService
{
    public async Task<AuthTokens?> LoginAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || string.IsNullOrEmpty(password))
            return null;

        var admin = await admins.GetByEmailAsync(normalized, ct);
        if (admin is null || !admin.IsActive || !passwords.Verify(password, admin.PasswordHash))
            return null;

        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(admin);
        var refreshToken = await refreshTokens.IssueAsync(admin, ct);
        return new AuthTokens(accessToken, refreshToken, expiresIn);
    }

    public async Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var rotated = await refreshTokens.RotateAsync(refreshToken, ct);
        if (rotated is null)
            return null;

        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(rotated.Value.Admin);
        return new AuthTokens(accessToken, rotated.Value.NewRefreshToken, expiresIn);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
            await refreshTokens.RevokeAsync(refreshToken, ct);
    }
}
