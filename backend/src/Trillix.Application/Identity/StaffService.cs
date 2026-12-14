using System.Net.Mail;
using Trillix.Application.Common;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;

namespace Trillix.Application.Identity;

public sealed record StaffCommand(string? FullName, string? Email, string? Password, bool IsActive);

public sealed record StaffItem(Guid Id, string FullName, string Email, string Role, bool IsActive, DateTime CreatedAt);

/// <summary>
/// A tenant's staff, managed from inside the tenant. tenantId comes from the caller's token, so one tenant can never
/// see or change another tenant's staff. actorId is the signed-in staff member, stored in the audit columns.
/// </summary>
public interface IStaffService
{
    Task<List<StaffItem>> ListAsync(Guid tenantId, CancellationToken ct);
    Task<Result<StaffItem>> CreateAsync(Guid tenantId, StaffCommand command, Guid actorId, CancellationToken ct);
    Task<Result> UpdateAsync(Guid tenantId, Guid id, StaffCommand command, Guid actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct);
}

public class StaffService(IStaffRepository staffMembers, IPasswordService passwords, IUnitOfWork unitOfWork) : IStaffService
{
    private const int MinPasswordLength = 12;   // same rule as the seeded SuperAdmin

    public async Task<List<StaffItem>> ListAsync(Guid tenantId, CancellationToken ct) =>
        (await staffMembers.ListByTenantAsync(tenantId, ct)).Select(ToItem).ToList();

    public async Task<Result<StaffItem>> CreateAsync(Guid tenantId, StaffCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command, passwordRequired: true, out var name, out var email) is { } error)
            return Result<StaffItem>.Invalid(error);
        if (await staffMembers.EmailExistsAsync(email, null, ct))
            return Result<StaffItem>.Conflict("Email is already in use.");

        var staff = new Staff
        {
            TenantId = tenantId,
            Role = StaffRole.Admin,   // the only tenant role today
            FullName = name,
            Email = email,
            PasswordHash = passwords.Hash(command.Password!),
            IsActive = command.IsActive,
            CreatedBy = actorId
        };
        staffMembers.Add(staff);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<StaffItem>.Ok(ToItem(staff));
    }

    public async Task<Result> UpdateAsync(Guid tenantId, Guid id, StaffCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command, passwordRequired: false, out var name, out var email) is { } error)
            return Result.Invalid(error);

        var staff = await GetInTenantAsync(tenantId, id, ct);
        if (staff is null) return Result.NotFound();
        if (id == actorId && !command.IsActive)
            return Result.Invalid("You cannot deactivate your own account.");
        if (await staffMembers.EmailExistsAsync(email, id, ct))
            return Result.Conflict("Email is already in use.");

        staff.FullName = name;
        staff.Email = email;
        staff.IsActive = command.IsActive;
        if (!string.IsNullOrEmpty(command.Password))
            staff.PasswordHash = passwords.Hash(command.Password);
        staff.UpdatedBy = actorId;
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct)
    {
        if (id == actorId) return Result.Invalid("You cannot delete your own account.");

        var staff = await GetInTenantAsync(tenantId, id, ct);
        if (staff is null) return Result.NotFound();

        staff.IsActive = false;   // also blocks refreshing the sessions they still have
        staff.UpdatedBy = actorId;
        staffMembers.Remove(staff);   // soft delete
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Staff of another tenant, or SuperAdmins, look like they do not exist.</summary>
    private async Task<Staff?> GetInTenantAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        await staffMembers.GetAsync(id, ct) is { } s && s.TenantId == tenantId ? s : null;

    private static string? Validate(StaffCommand command, bool passwordRequired, out string name, out string email)
    {
        name = command.FullName?.Trim() ?? "";
        email = command.Email?.Trim().ToLowerInvariant() ?? "";
        if (name.Length is 0 or > 200) return "Full name is required (max 200 characters).";
        if (email.Length > 256 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            return "A valid email is required.";
        if ((passwordRequired || !string.IsNullOrEmpty(command.Password)) && (command.Password?.Length ?? 0) < MinPasswordLength)
            return $"Password must be at least {MinPasswordLength} characters.";
        return null;
    }

    private static StaffItem ToItem(Staff s) => new(s.Id, s.FullName, s.Email, s.Role.ToString(), s.IsActive, s.CreatedAt);
}
