namespace Trillix.Domain.Identity;

public interface IStaffRepository
{
    Task<Staff?> GetByEmailAsync(string email, CancellationToken ct);
    Task<bool> AnyAsync(CancellationToken ct);
    void Add(Staff staff);
}
