using System.Security.Claims;
using Trillix.Application.Identity;

namespace Trillix.Api.Endpoints;

internal static class ClaimsPrincipalExtensions
{
    // The JWT "sub" claim holds the staff id; the bearer handler maps it to NameIdentifier.
    public static Guid StaffId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")!);

    /// <summary>The tenant a "Tenant" policy token works in.</summary>
    public static Guid TenantId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(TrillixClaims.TenantId)!);
}
