using Trillix.Domain.Common;

namespace Trillix.Domain.Identity;

public class Staff : AuditableEntity
{
    public Guid? TenantId { get; set; }   // null only for SuperAdmin (enforced by a check constraint)
    public StaffRole Role { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";   // never the plain password
    public bool IsActive { get; set; } = true;
}
