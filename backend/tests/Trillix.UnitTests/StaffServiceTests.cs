using Trillix.Application.Common;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;

namespace Trillix.UnitTests;

public class StaffServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly StaffCommand Lee = new("Lee Park", "lee@shop.test", "twelve-chars", true);
    private readonly Guid _store = Guid.NewGuid();
    private readonly Staff _sam;
    private readonly FakeStaff _staff = new();
    private readonly StaffService _service;

    public StaffServiceTests()
    {
        _sam = new Staff { TenantId = _store, Role = StaffRole.Admin, FullName = "Sam", Email = "sam@shop.test", PasswordHash = "old" };
        _staff.Items.Add(_sam);
        _service = new StaffService(_staff, new FakePasswords(), new FakeUnitOfWork());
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
    [InlineData(null, ResultStatus.Invalid)]
    public async Task A_new_password_needs_12_characters(string? password, ResultStatus expected) =>
        Assert.Equal(expected, (await _service.CreateAsync(_store, Lee with { Password = password }, _sam.Id, Ct)).Status);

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
        await _service.CreateAsync(_store, Lee, _sam.Id, Ct);
        Assert.Equal("hash:twelve-chars", _staff.Items.Single(s => s.Email == "lee@shop.test").PasswordHash);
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
}
