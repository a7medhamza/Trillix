using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public interface IRefreshTokenService
{
    Task<string> IssueAsync(Staff staff, CancellationToken ct = default);
    Task<(Staff Staff, string NewRefreshToken)?> RotateAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}
