namespace Trillix.Application.Identity;

public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn);

public interface IAdminAuthService
{
    /// <summary>
    /// Returns tokens, or null when the credentials are wrong, the staff member is inactive or may not enter the tenant.
    /// With a tenantSlug (the tenant's own login page) only that tenant's staff and SuperAdmins are accepted.
    /// </summary>
    Task<AuthTokens?> LoginAsync(string? email, string? password, string? tenantSlug, CancellationToken ct);

    /// <summary>
    /// Impersonation: tokens that let a SuperAdmin work inside a tenant under his own name.
    /// Null when the tenant does not exist or the caller is not an active SuperAdmin.
    /// </summary>
    Task<AuthTokens?> EnterTenantAsync(Guid superAdminId, Guid tenantId, CancellationToken ct);

    /// <summary>Rotates the refresh token; null when it is unknown, revoked or expired.</summary>
    Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken ct);

    Task LogoutAsync(string? refreshToken, CancellationToken ct);
}
