using Trillix.Application.Catalog;
using Trillix.Application.Common;
using Trillix.Domain.Catalog;

namespace Trillix.UnitTests;

public class ProductServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];

    private readonly Guid _store = Guid.NewGuid();
    private readonly Guid _staff = Guid.NewGuid();
    private readonly FakeProducts _products = new();
    private readonly FakeImageStorage _storage = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ProductService _service;

    public ProductServiceTests() => _service = new ProductService(_products, null!, _storage, _unitOfWork);   // the read side is not used here

    private static ImageUpload Png(string name = "a.png") => new(new MemoryStream(PngHeader), name, PngHeader.Length);

    private static ProductCommand Lamp(byte[]? version = null, int stock = 5) => new("Lamp", null, "L-1", 20m, stock, true, version);

    private Task<Result<CreatedProduct>> Create(params ImageUpload[] images) => _service.CreateAsync(_store, Lamp(), images, _staff, Ct);

    /// <summary>A stored product with this many photos.</summary>
    private async Task<Product> Stored(int photos)
    {
        await Create([.. Enumerable.Range(0, photos).Select(_ => Png())]);
        var product = _products.Items.Single();
        product.RowVersion = [1];
        return product;
    }

    [Fact]
    public async Task A_product_needs_a_photo()
    {
        Assert.Equal(ResultStatus.Invalid, (await Create()).Status);
        Assert.Empty(_products.Items);
    }

    [Fact]
    public async Task The_first_photo_is_the_main_one()
    {
        var product = await Stored(photos: 2);
        Assert.Equal([(true, 0), (false, 1)], product.Images.Select(i => (i.IsPrimary, i.SortOrder)));
        Assert.Equal(_storage.Files, product.Images.Select(i => i.FileName));
    }

    [Theory]
    [InlineData("text.png")]
    [InlineData("anim.gif")]
    [InlineData("empty.png")]
    [InlineData("big.png")]
    public async Task A_bad_photo_is_refused_and_named(string name)
    {
        var bad = name switch
        {
            "text.png" => new ImageUpload(new MemoryStream("not an image at all"u8.ToArray()), name, 19),
            "empty.png" => new ImageUpload(new MemoryStream(), name, 0),
            "big.png" => Png(name) with { Length = ProductService.MaxImageBytes + 1 },
            _ => Png(name)
        };

        var result = await Create(Png(), bad);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(name, result.Error);
        Assert.Empty(_storage.Files);
        Assert.Empty(_products.Items);
    }

    [Fact]
    public async Task At_most_10_photos()
    {
        var product = await Stored(photos: 9);

        Assert.Equal(ResultStatus.Invalid, (await _service.AddImagesAsync(_store, product.Id, [Png(), Png()], _staff, Ct)).Status);
        Assert.Equal(ResultStatus.Ok, (await _service.AddImagesAsync(_store, product.Id, [Png()], _staff, Ct)).Status);
        Assert.Equal(10, product.Images.Count);
    }

    [Fact]
    public async Task A_used_sku_is_refused()
    {
        await Stored(photos: 1);
        Assert.Equal(ResultStatus.Conflict, (await Create(Png())).Status);
    }

    [Theory]
    [InlineData(null, ResultStatus.Invalid)]
    [InlineData(new byte[] { 2 }, ResultStatus.Conflict)]
    [InlineData(new byte[] { 1 }, ResultStatus.Ok)]
    public async Task An_update_needs_the_current_version(byte[]? version, ResultStatus expected)
    {
        var product = await Stored(photos: 1);

        Assert.Equal(expected, (await _service.UpdateAsync(_store, product.Id, Lamp(version, stock: 9), _staff, Ct)).Status);
        Assert.Equal(expected == ResultStatus.Ok ? 9 : 5, product.StockQuantity);
    }

    [Fact]
    public async Task Deleting_the_main_photo_promotes_the_next()
    {
        var product = await Stored(photos: 2);
        var (main, next) = (product.Images[0], product.Images[1]);

        var result = await _service.DeleteImageAsync(_store, product.Id, main.Id, _staff, Ct);

        Assert.Equal((next.Id, true), (Assert.Single(result.Value!).Id, next.IsPrimary));
        Assert.Equal([next.FileName], _storage.Files);
    }

    [Fact]
    public async Task The_last_photo_stays()
    {
        var product = await Stored(photos: 1);

        Assert.Equal(ResultStatus.Conflict, (await _service.DeleteImageAsync(_store, product.Id, product.Images[0].Id, _staff, Ct)).Status);
        Assert.False(product.Images[0].IsDeleted);
        Assert.Single(_storage.Files);
    }

    [Fact]
    public async Task Making_a_photo_main_leaves_one_main()
    {
        var product = await Stored(photos: 3);

        await _service.SetPrimaryImageAsync(_store, product.Id, product.Images[2].Id, _staff, Ct);

        Assert.Equal(product.Images[2], Assert.Single(product.Images, i => i.IsPrimary));
    }

    [Fact]
    public async Task Files_are_removed_when_saving_fails()
    {
        _unitOfWork.FailWith = new IOException("database is down");

        await Assert.ThrowsAsync<IOException>(() => Create(Png(), Png()));
        Assert.Empty(_storage.Files);
    }
}
