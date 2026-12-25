using Microsoft.Extensions.Options;
using Trillix.Application.Identity;
using Trillix.Domain.Identity;

namespace Trillix.UnitTests;

public class RefreshTokenServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Guid _store = Guid.NewGuid();
    private readonly Staff _sam = new() { Email = "sam@shop.test" };
    private readonly FakeRefreshTokens _tokens;
    private readonly RefreshTokenService _service;

    public RefreshTokenServiceTests()
    {
        _tokens = new FakeRefreshTokens(new FakeStaff { Items = { _sam } });
        _service = new RefreshTokenService(_tokens, new FakeUnitOfWork(), Options.Create(new JwtOptions { RefreshTokenDays = 7 }));
    }

    [Fact]
    public async Task A_token_works_once()
    {
        var token = await _service.IssueAsync(_sam, _store, Ct);

        Assert.NotNull(await _service.RotateAsync(token, Ct));
        Assert.Null(await _service.RotateAsync(token, Ct));
    }

    [Fact]
    public async Task The_new_token_works_and_keeps_the_store()
    {
        var first = await _service.RotateAsync(await _service.IssueAsync(_sam, _store, Ct), Ct);
        var second = await _service.RotateAsync(first!.Value.NewRefreshToken, Ct);

        Assert.Equal((_sam, (Guid?)_store), (second!.Value.Staff, second.Value.TenantId));
    }

    [Fact]
    public async Task An_expired_token_is_refused()
    {
        var token = await _service.IssueAsync(_sam, _store, Ct);
        _tokens.Items.Single().ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        Assert.Null(await _service.RotateAsync(token, Ct));
    }

    [Fact]
    public async Task A_revoked_token_is_refused()
    {
        var token = await _service.IssueAsync(_sam, _store, Ct);
        await _service.RevokeAsync(token, Ct);
        Assert.Null(await _service.RotateAsync(token, Ct));
    }

    [Fact]
    public async Task An_inactive_staff_members_token_is_refused()
    {
        var token = await _service.IssueAsync(_sam, _store, Ct);
        _sam.IsActive = false;
        Assert.Null(await _service.RotateAsync(token, Ct));
    }

    [Fact]
    public async Task Only_the_hash_is_stored()
    {
        var token = await _service.IssueAsync(_sam, _store, Ct);

        var stored = Assert.Single(_tokens.Items);
        Assert.NotEqual(token, stored.TokenHash);
        Assert.Equal(64, stored.TokenHash.Length);   // SHA-256 in hex
    }
}
