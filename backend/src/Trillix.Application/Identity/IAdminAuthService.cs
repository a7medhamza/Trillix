namespace Trillix.Application.Identity;

public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn);

public interface IAdminAuthService
{
    /// <summary>Returns tokens, or null when the credentials are wrong or the admin is inactive.</summary>
    Task<AuthTokens?> LoginAsync(string? email, string? password, CancellationToken ct);

    /// <summary>Rotates the refresh token; null when it is unknown, revoked or expired.</summary>
    Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken ct);

    Task LogoutAsync(string? refreshToken, CancellationToken ct);
}
