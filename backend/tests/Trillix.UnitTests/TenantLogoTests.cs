using Trillix.Application.Catalog;
using Trillix.Application.Common;
using Trillix.Application.Tenancy;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

public class TenantLogoTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private readonly Tenant _shop = new() { Name = "Shop", Slug = "shop" };
    private readonly Guid _actor = Guid.NewGuid();
    private readonly FakeImageStorage _storage = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TenantService _service;

    public TenantLogoTests() => _service = new TenantService(new FakeTenants { Items = { _shop } }, _storage, _unitOfWork);

    private Task<Result> Upload(string name = "logo.png", byte[]? bytes = null, long? length = null, Guid? id = null) =>
        _service.SetLogoAsync(id ?? _shop.Id, new ImageUpload(new MemoryStream(bytes ?? Png), name, length ?? Png.Length), _actor, Ct);

    [Fact]
    public async Task A_new_logo_replaces_the_old_file()
    {
        Assert.Equal(ResultStatus.Ok, (await Upload()).Status);
        var first = _shop.Logo;
        Assert.Equal(ResultStatus.Ok, (await Upload()).Status);

        Assert.NotEqual(first, _shop.Logo);
        Assert.Equal([_shop.Logo!], _storage.Files);
        Assert.Equal(_actor, _shop.UpdatedBy);
    }

    [Fact]
    public async Task A_removed_logo_deletes_its_file()
    {
        await Upload();
        Assert.Equal(ResultStatus.Ok, (await _service.RemoveLogoAsync(_shop.Id, _actor, Ct)).Status);
        Assert.Null(_shop.Logo);
        Assert.Empty(_storage.Files);
        Assert.Equal(ResultStatus.Ok, (await _service.RemoveLogoAsync(_shop.Id, _actor, Ct)).Status);   // already gone
    }

    [Fact]
    public async Task A_bad_file_changes_nothing()
    {
        await Upload();
        var kept = _shop.Logo;

        Assert.Equal(ResultStatus.Invalid, (await Upload("logo.svg")).Status);
        Assert.Equal(ResultStatus.Invalid, (await Upload(bytes: new byte[12])).Status);   // not really a PNG
        Assert.Equal(ResultStatus.Invalid, (await Upload(length: TenantService.MaxLogoMegabytes * 1024 * 1024 + 1)).Status);
        Assert.Equal(ResultStatus.NotFound, (await Upload(id: Guid.NewGuid())).Status);

        Assert.Equal(kept, _shop.Logo);
        Assert.Equal([kept!], _storage.Files);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_old_file_only()
    {
        await Upload();
        var kept = _shop.Logo;
        _unitOfWork.FailWith = new InvalidOperationException("database down");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Upload());
        Assert.Equal([kept!], _storage.Files);
    }
}
