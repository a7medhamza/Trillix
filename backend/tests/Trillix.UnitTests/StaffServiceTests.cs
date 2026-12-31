using Microsoft.Extensions.Options;
using Trillix.Application.Common;
using Trillix.Application.Email;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

public class StaffServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly StaffCommand Lee = new("Lee Park", "lee@shop.test", null, true);
    private readonly Tenant _shop = new() { Name = "Shop", Slug = "shop" };
    private readonly Guid _store;
    private readonly Staff _sam;
    private readonly FakeStaff _staff = new();
    private readonly FakeEmails _emails = new();
    private readonly StaffService _service;

    public StaffServiceTests()
    {
        _store = _shop.Id;
        _sam = new Staff { TenantId = _store, Role = StaffRole.Admin, FullName = "Sam", Email = "sam@shop.test", PasswordHash = "old" };
        _staff.Items.Add(_sam);
        _service = new StaffService(_staff, new FakeTenants { Items = { _shop } }, new FakePasswords(), new FakeUnitOfWork(), _emails,
            Options.Create(new EmailOptions { AdminUrl = "https://admin.test", StorefrontUrl = "https://shop.test" }));
    }

    private static StaffCommand Sam(string? password = null, bool active = true) => new("Sam", "sam@shop.test", password, active);

    [Fact]
    public async Task You_cannot_deactivate_yourself()
    {
        Assert.Equal(ResultStatus.Invalid, (await _service.UpdateAsync(_store, _sam.Id, Sam(active: false), _sam.Id, Ct)).Status);
        Assert.True(_sam.IsActive);
    }

    [Fact]
    public async Task You_cannot_delete_yourself()
    {
        Assert.Equal(ResultStatus.Invalid, (await _service.DeleteAsync(_store, _sam.Id, _sam.Id, Ct)).Status);
        Assert.False(_sam.IsDeleted);
    }

    [Theory]
    [InlineData("eleven-char", ResultStatus.Invalid)]
    [InlineData("twelve-chars", ResultStatus.Ok)]
    public async Task A_new_password_needs_12_characters(string password, ResultStatus expected) =>
        Assert.Equal(expected, (await _service.UpdateAsync(_store, _sam.Id, Sam(password), _sam.Id, Ct)).Status);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // a deleted member's email stays taken
    public async Task An_email_in_use_is_refused(bool ownerDeleted)
    {
        _sam.IsDeleted = ownerDeleted;
        Assert.Equal(ResultStatus.Conflict,
            (await _service.CreateAsync(_store, Lee with { Email = " SAM@shop.test" }, Guid.NewGuid(), Ct)).Status);
    }

    [Fact]
    public async Task The_stored_password_is_hashed()
    {
        await _service.UpdateAsync(_store, _sam.Id, Sam("twelve-chars"), _sam.Id, Ct);
        Assert.Equal("hash:twelve-chars", _sam.PasswordHash);
    }

    [Fact]
    public async Task Leaving_the_password_empty_keeps_it()
    {
        Assert.Equal(ResultStatus.Ok, (await _service.UpdateAsync(_store, _sam.Id, Sam(password: ""), _sam.Id, Ct)).Status);
        Assert.Equal("old", _sam.PasswordHash);
    }

    [Fact]
    public async Task Staff_of_another_store_are_not_found()
    {
        var (otherStore, actor) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(ResultStatus.NotFound, (await _service.UpdateAsync(otherStore, _sam.Id, Sam(), actor, Ct)).Status);
        Assert.Equal(ResultStatus.NotFound, (await _service.DeleteAsync(otherStore, _sam.Id, actor, Ct)).Status);
        Assert.False(_sam.IsDeleted);
    }

    /// <summary>Adds Lee, who then has a link and no password.</summary>
    private async Task<Staff> InviteLee()
    {
        Assert.Equal(ResultStatus.Ok, (await _service.CreateAsync(_store, Lee, _sam.Id, Ct)).Status);
        return _staff.Items.Single(s => s.Email == "lee@shop.test");
    }

    private Task<Result> Activate(string token, string password = "twelve-chars") => _service.ActivateAsync(token, password, Ct);

    [Fact]
    public async Task Adding_staff_emails_a_link_and_sets_no_password()
    {
        var result = await _service.CreateAsync(_store, Lee with { Password = "chosen-by-admin" }, _sam.Id, Ct);
        var lee = _staff.Items.Single(s => s.Email == "lee@shop.test");

        Assert.True(result.Value!.EmailSent);
        Assert.True(result.Value.Staff.Invited);
        Assert.Equal("", lee.PasswordHash);
        Assert.Equal("lee@shop.test", Assert.Single(_emails.Sent).To);
        Assert.Equal(SecretToken.Hash(_emails.LastToken), lee.ActivationTokenHash);
        Assert.InRange(lee.ActivationExpiresAt!.Value, DateTime.UtcNow.AddHours(47.9), DateTime.UtcNow.AddHours(48));
    }

    [Fact]
    public async Task A_failed_email_keeps_the_staff_member()
    {
        _emails.Fail = true;

        var result = await _service.CreateAsync(_store, Lee, _sam.Id, Ct);

        Assert.Equal((ResultStatus.Ok, false), (result.Status, result.Value!.EmailSent));
        Assert.Contains(_staff.Items, s => s.Email == "lee@shop.test");
    }

    [Fact]
    public async Task The_link_sets_the_password_once()
    {
        var lee = await InviteLee();

        Assert.Equal(ResultStatus.Ok, (await Activate(_emails.LastToken)).Status);
        Assert.Equal("hash:twelve-chars", lee.PasswordHash);
        Assert.Equal(ResultStatus.Invalid, (await Activate(_emails.LastToken, "another-password")).Status);
        Assert.Equal("hash:twelve-chars", lee.PasswordHash);
    }

    [Fact]
    public async Task A_short_password_keeps_the_link_usable()
    {
        await InviteLee();

        Assert.Equal(ResultStatus.Invalid, (await Activate(_emails.LastToken, "eleven-char")).Status);
        Assert.Equal(ResultStatus.Ok, (await Activate(_emails.LastToken)).Status);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("deactivated")]
    [InlineData("deleted")]
    [InlineData("wrong")]
    [InlineData("empty")]
    public async Task A_bad_link_is_refused(string problem)
    {
        var lee = await InviteLee();
        if (problem == "expired") lee.ActivationExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        if (problem == "deactivated") lee.IsActive = false;
        if (problem == "deleted") lee.IsDeleted = true;

        var result = await Activate(problem switch { "wrong" => "wrong", "empty" => "", _ => _emails.LastToken });

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal("", lee.PasswordHash);
    }

    [Fact]
    public async Task Resending_replaces_the_old_link()
    {
        var lee = await InviteLee();
        var old = _emails.LastToken;

        Assert.True((await _service.ResendInviteAsync(_store, lee.Id, _sam.Id, Ct)).Value!.EmailSent);
        Assert.Equal(ResultStatus.Invalid, (await Activate(old)).Status);
        Assert.Equal(ResultStatus.Ok, (await Activate(_emails.LastToken)).Status);
    }

    [Fact]
    public async Task Resending_needs_an_invited_active_member_of_the_store()
    {
        Assert.Equal(ResultStatus.Conflict, (await _service.ResendInviteAsync(_store, _sam.Id, _sam.Id, Ct)).Status);

        var lee = await InviteLee();
        Assert.Equal(ResultStatus.NotFound, (await _service.ResendInviteAsync(Guid.NewGuid(), lee.Id, _sam.Id, Ct)).Status);
        lee.IsActive = false;
        Assert.Equal(ResultStatus.Conflict, (await _service.ResendInviteAsync(_store, lee.Id, _sam.Id, Ct)).Status);
        Assert.Single(_emails.Sent);
    }

    [Fact]
    public async Task Changing_an_invited_email_cancels_the_link()
    {
        var lee = await InviteLee();

        await _service.UpdateAsync(_store, lee.Id, Lee with { FullName = "Lee P." }, _sam.Id, Ct);
        Assert.NotNull(lee.ActivationTokenHash);   // another change keeps it
        await _service.UpdateAsync(_store, lee.Id, Lee with { Email = "lee.park@shop.test" }, _sam.Id, Ct);

        Assert.Equal(ResultStatus.Invalid, (await Activate(_emails.LastToken)).Status);
    }

    [Fact]
    public async Task Setting_a_password_ends_the_invitation()
    {
        var lee = await InviteLee();
        await _service.UpdateAsync(_store, lee.Id, Lee with { Password = "set-by-admin-1" }, _sam.Id, Ct);

        Assert.Equal(ResultStatus.Invalid, (await Activate(_emails.LastToken)).Status);
        Assert.Equal("hash:set-by-admin-1", lee.PasswordHash);
    }
}
