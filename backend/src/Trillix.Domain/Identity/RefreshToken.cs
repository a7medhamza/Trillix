using Trillix.Domain.Common;

namespace Trillix.Domain.Identity;

// Append-only: rows are only created and revoked, so no audit columns.
public class RefreshToken : BaseEntity
{
    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid? TenantId { get; set; }   // tenant the session works in; null = the platform (SuperAdmin only)
}
