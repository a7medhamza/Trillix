using System.Net.Mail;
using Microsoft.Extensions.Options;
using Trillix.Application.Common;
using Trillix.Application.Email;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Identity;

public sealed record StaffCommand(string? FullName, string? Email, string? Password, bool IsActive);

public sealed record StaffItem(Guid Id, string FullName, string Email, string Role, bool IsActive, bool Invited, DateTime CreatedAt);

/// <param name="EmailSent">False when the activation email failed: the member is saved, and the link can be sent again.</param>
public sealed record StaffInvite(StaffItem Staff, bool EmailSent);

/// <summary>
/// A tenant's staff, managed from inside the tenant. tenantId comes from the caller's token, so one tenant can never
/// see or change another tenant's staff. actorId is the signed-in staff member, stored in the audit columns.
/// </summary>
public interface IStaffService
{
    Task<List<StaffItem>> ListAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Adds an active member without a password and emails them a link to choose it. The command's password and
    /// IsActive are not used.
    /// </summary>
    Task<Result<StaffInvite>> CreateAsync(Guid tenantId, StaffCommand command, Guid actorId, CancellationToken ct);

    /// <summary>Emails a new link to a member who has not chosen a password yet. Older links stop working.</summary>
    Task<Result<StaffInvite>> ResendInviteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct);

    /// <summary>The invited member chooses their password. The token from the email is their only proof.</summary>
    Task<Result> ActivateAsync(string? token, string? password, CancellationToken ct);

    Task<Result> UpdateAsync(Guid tenantId, Guid id, StaffCommand command, Guid actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct);
}

public class StaffService(
    IStaffRepository staffMembers,
    ITenantRepository tenants,
    IPasswordService passwords,
    IUnitOfWork unitOfWork,
    IEmailSender emails,
    IOptions<EmailOptions> emailOptions) : IStaffService
{
    private const int MinPasswordLength = 12;   // same rule as the seeded SuperAdmin
    private static readonly TimeSpan ActivationLifetime = TimeSpan.FromHours(48);

    public async Task<List<StaffItem>> ListAsync(Guid tenantId, CancellationToken ct) =>
        (await staffMembers.ListByTenantAsync(tenantId, ct)).Select(ToItem).ToList();

    public async Task<Result<StaffInvite>> CreateAsync(Guid tenantId, StaffCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command with { Password = null }, out var name, out var email) is { } error)
            return Result<StaffInvite>.Invalid(error);
        if (await staffMembers.EmailExistsAsync(email, null, ct))
            return Result<StaffInvite>.Conflict("Email is already in use.");
        if (await tenants.GetAsync(tenantId, ct) is not { } store) return Result<StaffInvite>.NotFound();

        var staff = new Staff
        {
            TenantId = tenantId,
            Role = StaffRole.Admin,   // the only tenant role today
            FullName = name,
            Email = email,
            CreatedBy = actorId
        };
        staffMembers.Add(staff);
        return await InviteAsync(store, staff, ct);
    }

    public async Task<Result<StaffInvite>> ResendInviteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct)
    {
        var staff = await GetInTenantAsync(tenantId, id, ct);
        if (staff is null || await tenants.GetAsync(tenantId, ct) is not { } store) return Result<StaffInvite>.NotFound();
        if (!IsInvited(staff)) return Result<StaffInvite>.Conflict("This person has already chosen a password.");
        if (!staff.IsActive) return Result<StaffInvite>.Conflict("This account is deactivated. Make it active first.");

        staff.UpdatedBy = actorId;
        return await InviteAsync(store, staff, ct);
    }

    public async Task<Result> ActivateAsync(string? token, string? password, CancellationToken ct)
    {
        var staff = string.IsNullOrEmpty(token) ? null : await staffMembers.GetByActivationHashAsync(SecretToken.Hash(token), ct);
        if (staff is not { IsActive: true } || staff.ActivationExpiresAt is not { } expires || expires <= DateTime.UtcNow)
            return Result.Invalid("This link is invalid or has expired. Ask your administrator for a new one.");
        if (PasswordError(password) is { } error) return Result.Invalid(error);

        SetPassword(staff, password!);
        staff.UpdatedBy = staff.Id;
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Saves the member with a new link, then emails it.</summary>
    private async Task<Result<StaffInvite>> InviteAsync(Tenant store, Staff staff, CancellationToken ct)
    {
        var token = SecretToken.Create();
        staff.ActivationTokenHash = SecretToken.Hash(token);
        staff.ActivationExpiresAt = DateTime.UtcNow + ActivationLifetime;
        await unitOfWork.SaveChangesAsync(ct);

        var sent = await emails.SendAsync(EmailTemplates.StaffActivation(emailOptions.Value, store, staff, token));
        return Result<StaffInvite>.Ok(new StaffInvite(ToItem(staff), sent));
    }

    private void SetPassword(Staff staff, string password)
    {
        staff.PasswordHash = passwords.Hash(password);
        CancelLink(staff);
    }

    private static void CancelLink(Staff staff) => (staff.ActivationTokenHash, staff.ActivationExpiresAt) = (null, null);

    private static bool IsInvited(Staff staff) => staff.PasswordHash == "";

    public async Task<Result> UpdateAsync(Guid tenantId, Guid id, StaffCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command, out var name, out var email) is { } error)
            return Result.Invalid(error);

        var staff = await GetInTenantAsync(tenantId, id, ct);
        if (staff is null) return Result.NotFound();
        if (id == actorId && !command.IsActive)
            return Result.Invalid("You cannot deactivate your own account.");
        if (await staffMembers.EmailExistsAsync(email, id, ct))
            return Result.Conflict("Email is already in use.");

        staff.FullName = name;
        if (staff.Email != email) CancelLink(staff);   // it went to the old address
        staff.Email = email;
        staff.IsActive = command.IsActive;
        if (!string.IsNullOrEmpty(command.Password))
            SetPassword(staff, command.Password);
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

    private static string? Validate(StaffCommand command, out string name, out string email)
    {
        name = command.FullName?.Trim() ?? "";
        email = command.Email?.Trim().ToLowerInvariant() ?? "";
        if (name.Length is 0 or > 200) return "Full name is required (max 200 characters).";
        if (email.Length > 256 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            return "A valid email is required.";
        return string.IsNullOrEmpty(command.Password) ? null : PasswordError(command.Password);
    }

    private static string? PasswordError(string? password) =>
        (password?.Length ?? 0) < MinPasswordLength ? $"Password must be at least {MinPasswordLength} characters." : null;

    private static StaffItem ToItem(Staff s) => new(s.Id, s.FullName, s.Email, s.Role.ToString(), s.IsActive, IsInvited(s), s.CreatedAt);
}
