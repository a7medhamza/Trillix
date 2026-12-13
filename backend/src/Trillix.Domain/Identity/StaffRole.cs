namespace Trillix.Domain.Identity;

public enum StaffRole
{
    SuperAdmin,   // platform operator: manages tenants, has no tenant
    Admin         // manages everything inside one tenant
}
