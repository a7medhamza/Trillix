using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;

namespace Trillix.Api.Auth;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddTrillixAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
                  ?? throw new InvalidOperationException("Jwt configuration is missing.");

        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddAuthorization(options =>
        {
            // SuperAdmin has full access, so it also passes the tenant Admin policy.
            options.AddPolicy("Admin", p => p.RequireRole(nameof(StaffRole.Admin), nameof(StaffRole.SuperAdmin)));
            // Platform console: a SuperAdmin token that is not inside a tenant, so impersonation cannot manage tenants.
            options.AddPolicy("SuperAdmin", p => p
                .RequireRole(nameof(StaffRole.SuperAdmin))
                .RequireAssertion(c => !c.User.HasClaim(c => c.Type == TrillixClaims.TenantId)));
            // A tenant's own pages: any token issued for a tenant (its staff, or a SuperAdmin who entered it).
            options.AddPolicy("Tenant", p => p.RequireClaim(TrillixClaims.TenantId));
        });

        return services;
    }
}
