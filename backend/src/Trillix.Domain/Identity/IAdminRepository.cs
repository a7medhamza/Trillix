namespace Trillix.Domain.Identity;

public interface IAdminRepository
{
    Task<Admin?> GetByEmailAsync(string email, CancellationToken ct);
    Task<bool> AnyAsync(CancellationToken ct);
    void Add(Admin admin);
}
