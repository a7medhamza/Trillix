using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Identity;

public class AdminAuthService(
    IStaffRepository staffMembers,
    ITenantRepository tenants,
    IPasswordService passwords,
    IJwtAccessTokenService accessTokens,
    IRefreshTokenService refreshTokens) : IAdminAuthService
{
    public async Task<AuthTokens?> LoginAsync(string? email, string? password, string? tenantSlug, CancellationToken ct)
    {
        var normalized = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || string.IsNullOrEmpty(password))
            return null;

        Tenant? tenant = null;
        if (!string.IsNullOrWhiteSpace(tenantSlug))
        {
            tenant = await tenants.GetBySlugAsync(tenantSlug.Trim().ToLowerInvariant(), ct);
            if (tenant is null) return null;   // same answer as wrong credentials: slugs are not probed
        }

        var staff = await staffMembers.GetByEmailAsync(normalized, ct);
        if (staff is null || !staff.IsActive || staff.PasswordHash == "" || !passwords.Verify(password, staff.PasswordHash) || !CanEnter(staff, tenant))
            return null;

        return await IssueAsync(staff, tenant, ct);
    }

    public async Task<AuthTokens?> EnterTenantAsync(Guid superAdminId, Guid tenantId, CancellationToken ct)
    {
        var staff = await staffMembers.GetAsync(superAdminId, ct);
        var tenant = await tenants.GetAsync(tenantId, ct);
        if (staff is not { IsActive: true, Role: StaffRole.SuperAdmin } || tenant is null)
            return null;

        return await IssueAsync(staff, tenant, ct);
    }

    public async Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var rotated = await refreshTokens.RotateAsync(refreshToken, ct);
        if (rotated is null)
            return null;

        var (staff, tenantId, newRefreshToken) = rotated.Value;
        var tenant = tenantId is { } id ? await tenants.GetAsync(id, ct) : null;
        // The tenant may have been deleted or deactivated, or the staff member moved, since the session began.
        if ((tenantId is not null && tenant is null) || !CanEnter(staff, tenant))
        {
            await refreshTokens.RevokeAsync(newRefreshToken, ct);
            return null;
        }

        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(staff, tenant);
        return new AuthTokens(accessToken, newRefreshToken, expiresIn);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
            await refreshTokens.RevokeAsync(refreshToken, ct);
    }

    /// <summary>
    /// The platform (no tenant) is for SuperAdmins only. A tenant accepts SuperAdmins, even when inactive so they can
    /// fix it, and its own active staff.
    /// </summary>
    private static bool CanEnter(Staff staff, Tenant? tenant) =>
        staff.Role == StaffRole.SuperAdmin || (tenant is { IsActive: true } && staff.TenantId == tenant.Id);

    private async Task<AuthTokens> IssueAsync(Staff staff, Tenant? tenant, CancellationToken ct)
    {
        var (accessToken, expiresIn) = accessTokens.CreateAccessToken(staff, tenant);
        var refreshToken = await refreshTokens.IssueAsync(staff, tenant?.Id, ct);
        return new AuthTokens(accessToken, refreshToken, expiresIn);
    }
}
