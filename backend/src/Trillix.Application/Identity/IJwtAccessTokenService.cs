using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Identity;

public interface IJwtAccessTokenService
{
    /// <param name="tenant">The tenant the token works in; null for a platform (SuperAdmin) token.</param>
    (string Token, int ExpiresInSeconds) CreateAccessToken(Staff staff, Tenant? tenant);
}
