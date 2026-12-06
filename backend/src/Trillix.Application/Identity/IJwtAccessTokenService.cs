using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public interface IJwtAccessTokenService
{
    (string Token, int ExpiresInSeconds) CreateAccessToken(Admin admin);
}
