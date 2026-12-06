using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public interface IRefreshTokenService
{
    Task<string> IssueAsync(Admin admin, CancellationToken ct = default);
    Task<(Admin Admin, string NewRefreshToken)?> RotateAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}
