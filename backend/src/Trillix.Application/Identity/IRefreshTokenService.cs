using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public interface IRefreshTokenService
{
    /// <param name="tenantId">The tenant the session works in; kept when the token is rotated.</param>
    Task<string> IssueAsync(Staff staff, Guid? tenantId, CancellationToken ct = default);
    Task<(Staff Staff, Guid? TenantId, string NewRefreshToken)?> RotateAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}
