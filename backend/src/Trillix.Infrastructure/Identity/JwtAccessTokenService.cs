using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.Infrastructure.Identity;

public class JwtAccessTokenService(IOptions<JwtOptions> options) : IJwtAccessTokenService
{
    private readonly JwtOptions _jwt = options.Value;

    public (string Token, int ExpiresInSeconds) CreateAccessToken(Staff staff, Tenant? tenant)
    {
        var expiresIn = _jwt.AccessTokenMinutes * 60;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, staff.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, staff.Email),
            new Claim(ClaimTypes.Name, staff.FullName),
            new Claim(ClaimTypes.Role, staff.Role.ToString())
        };
        if (tenant is not null)
        {
            claims.Add(new Claim(TrillixClaims.TenantId, tenant.Id.ToString()));
            claims.Add(new Claim(TrillixClaims.TenantSlug, tenant.Slug));
        }

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwt.AccessTokenMinutes),
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresIn);
    }
}
