using Trillix.Domain.Common;

namespace Trillix.Domain.Identity;

public class Admin : BaseEntity
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";   // never the plain password
    public bool IsActive { get; set; } = true;
}
