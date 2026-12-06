using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

/// <summary>Refresh-token lifecycle: issue, rotate (one use only), revoke. Only hashes are stored.</summary>
public class RefreshTokenService(
    IAdminRefreshTokenRepository tokens,
    IUnitOfWork unitOfWork,
    IOptions<JwtOptions> options) : IRefreshTokenService
{
    private readonly JwtOptions _jwt = options.Value;

    public async Task<string> IssueAsync(Admin admin, CancellationToken ct = default)
    {
        var token = GenerateToken();
        tokens.Add(NewRow(admin.Id, token));
        await unitOfWork.SaveChangesAsync(ct);
        return token;
    }

    public async Task<(Admin Admin, string NewRefreshToken)?> RotateAsync(string refreshToken, CancellationToken ct = default)
    {
        var row = await tokens.GetUnrevokedByHashAsync(Hash(refreshToken), ct);
        if (row is null || row.ExpiresAt <= DateTime.UtcNow || !row.Admin.IsActive)
            return null;

        row.RevokedAt = DateTime.UtcNow;
        var newToken = GenerateToken();
        tokens.Add(NewRow(row.AdminId, newToken));
        await unitOfWork.SaveChangesAsync(ct);
        return (row.Admin, newToken);
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        var row = await tokens.GetUnrevokedByHashAsync(Hash(refreshToken), ct);
        if (row is null) return;

        row.RevokedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
    }

    private AdminRefreshToken NewRow(Guid adminId, string token) => new()
    {
        AdminId = adminId,
        TokenHash = Hash(token),
        ExpiresAt = DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays),
        CreatedAt = DateTime.UtcNow
    };

    private static string GenerateToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
