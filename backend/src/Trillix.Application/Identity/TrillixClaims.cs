namespace Trillix.Application.Identity;

/// <summary>Custom JWT claims. A token with them works inside that tenant; a token without them is a platform (SuperAdmin) token.</summary>
public static class TrillixClaims
{
    public const string TenantId = "tenant_id";
    public const string TenantSlug = "tenant_slug";
}
