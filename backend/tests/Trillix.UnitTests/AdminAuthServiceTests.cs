using Microsoft.Extensions.Options;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

public class AdminAuthServiceTests
{
    private const string Password = "a-long-password";
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Tenant _shop = new() { Name = "Shop", Slug = "shop" };
    private readonly Tenant _other = new() { Name = "Other", Slug = "other" };
    private readonly Staff _sam;
    private readonly Staff _root;
    private readonly FakeRefreshTokens _tokens;
    private readonly AdminAuthService _auth;

    public AdminAuthServiceTests()
    {
        var passwords = new FakePasswords();
        _sam = new Staff { TenantId = _shop.Id, Role = StaffRole.Admin, Email = "sam@shop.test", PasswordHash = passwords.Hash(Password) };
        _root = new Staff { Role = StaffRole.SuperAdmin, Email = "root@platform.test", PasswordHash = passwords.Hash(Password) };
        var staff = new FakeStaff { Items = { _sam, _root } };
        var tenants = new FakeTenants { Items = { _shop, _other } };
        _tokens = new FakeRefreshTokens(staff);
        var sessions = new RefreshTokenService(_tokens, new FakeUnitOfWork(), Options.Create(new JwtOptions { RefreshTokenDays = 7 }));
        _auth = new AdminAuthService(staff, tenants, passwords, new FakeAccessTokens(), sessions);
    }

    [Theory]
    [InlineData("sam@shop.test")]
    [InlineData("  SAM@Shop.Test ")]   // capitals and spaces are forgiven
    public async Task Staff_can_sign_in_to_their_own_store(string email)
    {
        var tokens = await _auth.LoginAsync(email, Password, "shop", Ct);
        Assert.Equal($"access:{_sam.Id}:{_shop.Id}", tokens?.AccessToken);
    }

    [Fact]
    public async Task A_super_admin_signs_in_to_the_platform()
    {
        var tokens = await _auth.LoginAsync("root@platform.test", Password, null, Ct);
        Assert.Equal($"access:{_root.Id}:", tokens?.AccessToken);
    }

    [Theory]
    [InlineData("sam@shop.test", "wrong-password", "shop")]
    [InlineData("nobody@shop.test", Password, "shop")]
    [InlineData("sam@shop.test", Password, "other")]      // another store
    [InlineData("sam@shop.test", Password, "no-such-store")]
    [InlineData("sam@shop.test", Password, null)]         // the platform is for SuperAdmins
    [InlineData("sam@shop.test", "", "shop")]
    public async Task Sign_in_is_refused(string email, string password, string? slug)
    {
        Assert.Null(await _auth.LoginAsync(email, password, slug, Ct));
        Assert.Empty(_tokens.Items);
    }

    [Fact]
    public async Task Inactive_staff_cannot_sign_in()
    {
        _sam.IsActive = false;
        Assert.Null(await _auth.LoginAsync("sam@shop.test", Password, "shop", Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("any-password")]
    public async Task An_invited_member_cannot_sign_in(string password)
    {
        _sam.PasswordHash = "";   // no password chosen yet
        Assert.Null(await _auth.LoginAsync("sam@shop.test", password, "shop", Ct));
    }

    [Fact]
    public async Task Staff_cannot_sign_in_to_an_inactive_store()
    {
        _shop.IsActive = false;
        Assert.Null(await _auth.LoginAsync("sam@shop.test", Password, "shop", Ct));
    }

    [Fact]
    public async Task A_super_admin_can_enter_an_inactive_store()
    {
        _shop.IsActive = false;
        var tokens = await _auth.EnterTenantAsync(_root.Id, _shop.Id, Ct);
        Assert.Equal($"access:{_root.Id}:{_shop.Id}", tokens?.AccessToken);
    }

    [Fact]
    public async Task Store_staff_cannot_enter_a_store_as_super_admin() =>
        Assert.Null(await _auth.EnterTenantAsync(_sam.Id, _shop.Id, Ct));

    [Fact]
    public async Task Refreshing_fails_once_the_store_is_inactive()
    {
        var tokens = await _auth.LoginAsync("sam@shop.test", Password, "shop", Ct);
        _shop.IsActive = false;

        Assert.Null(await _auth.RefreshAsync(tokens!.RefreshToken, Ct));
        Assert.All(_tokens.Items, t => Assert.NotNull(t.RevokedAt));   // no usable token is left behind
    }
}
