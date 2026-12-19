using System.Text.RegularExpressions;
using Trillix.Application.Common;
using Trillix.Domain.Catalog;
using Trillix.Domain.Common;

namespace Trillix.Application.Catalog;

public class ProductService(
    IProductRepository products,
    IProductQueries queries,
    IImageStorage storage,
    IUnitOfWork unitOfWork) : IProductService
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxImagesPerProduct = 10;   // keeps one store from filling the disk

    private static readonly Dictionary<string, string> AllowedImageTypes = new()
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public Task<List<ProductListItem>> ListAsync(Guid tenantId, CancellationToken ct) => queries.ListAsync(tenantId, ct);

    public Task<ProductDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) => queries.GetAsync(tenantId, id, ct);

    /// <summary>A product starts with at least one photo: shoppers never see it without one.</summary>
    public async Task<Result<CreatedProduct>> CreateAsync(
        Guid tenantId, ProductCommand command, IReadOnlyList<ImageUpload> images, Guid actorId, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result<CreatedProduct>.Invalid(error);
        if (await ValidateImagesAsync(images, existing: 0, ct) is { } imageError) return Result<CreatedProduct>.Invalid(imageError);

        var sku = command.Sku!.Trim();
        if (await products.SkuExistsAsync(tenantId, sku, null, ct))
            return Result<CreatedProduct>.Conflict("SKU already exists.");

        var product = new Product
        {
            TenantId = tenantId,
            Name = command.Name!.Trim(),
            Slug = await UniqueSlugAsync(tenantId, Slugify(command.Name), ct),
            Description = Clean(command.Description),
            Sku = sku,
            Price = command.Price,
            StockQuantity = command.StockQuantity,
            IsActive = command.IsActive,
            CreatedBy = actorId
        };
        products.Add(product);
        await SaveWithImagesAsync(product.Id, [], images, actorId, ct);

        return Result<CreatedProduct>.Ok(new CreatedProduct(product.Id, product.Name, product.Slug, product.Sku));
    }

    public async Task<Result> UpdateAsync(Guid tenantId, Guid id, ProductCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result.Invalid(error);

        var product = await products.GetAsync(tenantId, id, ct);
        if (product is null) return Result.NotFound();
        // Stock moves without the form knowing (orders, cancellations): saving an old form would undo them.
        if (command.RowVersion is null) return Result.Invalid("rowVersion is required: send the one the product was read with.");
        if (!command.RowVersion.AsSpan().SequenceEqual(product.RowVersion))
            return Result.Conflict("This product changed after you opened it (an order, a cancellation or another edit). Reopen it to see the new stock, then save again.");

        var sku = command.Sku!.Trim();
        if (await products.SkuExistsAsync(tenantId, sku, id, ct))
            return Result.Conflict("SKU already exists.");

        product.Name = command.Name!.Trim();
        product.Description = Clean(command.Description);
        product.Sku = sku;
        product.Price = command.Price;
        product.StockQuantity = command.StockQuantity;
        product.IsActive = command.IsActive;
        product.UpdatedBy = actorId;
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(Guid tenantId, Guid id, Guid actorId, CancellationToken ct)
    {
        var product = await products.GetAsync(tenantId, id, ct);
        if (product is null) return Result.NotFound();

        product.IsActive = false;
        product.UpdatedBy = actorId;
        products.Remove(product);   // soft delete
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    // Photo changes leave the product row alone: its row version guards stock in an open edit form, and a photo
    // added meanwhile must not make that form look stale (or, refreshed, let it overwrite a sale).
    // Each runs under a lock on the product, so two at once can't both pass the count checks.

    public Task<Result<List<ProductImageItem>>> AddImagesAsync(
        Guid tenantId, Guid id, IReadOnlyList<ImageUpload> images, Guid actorId, CancellationToken ct) =>
        WithImagesAsync(tenantId, id, async product =>
        {
            var current = Live(product);
            if (await ValidateImagesAsync(images, current.Count, ct) is { } error) return Result.Invalid(error);
            await SaveWithImagesAsync(product.Id, current, images, actorId, ct);
            return null;
        }, ct);

    /// <summary>The last photo can't go: a product always has one. The main photo passes to the next one.</summary>
    public Task<Result<List<ProductImageItem>>> DeleteImageAsync(
        Guid tenantId, Guid id, Guid imageId, Guid actorId, CancellationToken ct)
    {
        string? deletedFile = null;
        return WithImagesAsync(tenantId, id, async product =>
        {
            var current = Live(product);
            if (current.FirstOrDefault(i => i.Id == imageId) is not { } image) return Result.NotFound();
            if (current.Count == 1) return Result.Conflict("A product needs at least one photo: add another one before deleting this one.");

            image.UpdatedBy = actorId;
            products.RemoveImage(image);   // soft delete
            if (image.IsPrimary)
            {
                var next = current.First(i => i != image);
                next.IsPrimary = true;
                next.UpdatedBy = actorId;
            }
            await unitOfWork.SaveChangesAsync(ct);
            deletedFile = image.FileName;
            return null;
        }, ct, after: () => storage.DeleteAsync(deletedFile!, CancellationToken.None));   // once committed: no longer public
    }

    /// <summary>The main photo is the one shoppers see first, in lists and on the product page.</summary>
    public Task<Result<List<ProductImageItem>>> SetPrimaryImageAsync(
        Guid tenantId, Guid id, Guid imageId, Guid actorId, CancellationToken ct) =>
        WithImagesAsync(tenantId, id, async product =>
        {
            var current = Live(product);
            if (current.All(i => i.Id != imageId)) return Result.NotFound();
            foreach (var image in current.Where(i => i.IsPrimary != (i.Id == imageId)))
            {
                image.IsPrimary = image.Id == imageId;
                image.UpdatedBy = actorId;
            }
            await unitOfWork.SaveChangesAsync(ct);
            return null;
        }, ct);

    /// <summary>Runs a photo change under the product lock; returns the photos as they are after it.</summary>
    /// <param name="change">Returns null when done, or the failure that refuses it.</param>
    private async Task<Result<List<ProductImageItem>>> WithImagesAsync(
        Guid tenantId, Guid id, Func<Product, Task<Result?>> change, CancellationToken ct, Func<Task>? after = null)
    {
        var result = await unitOfWork.InTransactionAsync(async () =>
        {
            await products.LockAsync(id, ct);
            var product = await products.GetWithImagesAsync(tenantId, id, ct);
            if (product is null) return Result<List<ProductImageItem>>.NotFound();

            return await change(product) is { } failure
                ? Result<List<ProductImageItem>>.Fail(failure)
                : Result<List<ProductImageItem>>.Ok(
                    Live(product).Select(i => new ProductImageItem(i.Id, i.FileName, i.IsPrimary, i.SortOrder)).ToList());
        }, ct);
        if (result.Status == ResultStatus.Ok && after is not null) await after();
        return result;
    }

    private static List<ProductImage> Live(Product product) =>
        product.Images.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder).ToList();

    private async Task<string?> ValidateImagesAsync(IReadOnlyList<ImageUpload> images, int existing, CancellationToken ct)
    {
        if (images.Count == 0) return "Add at least one photo (JPG, PNG or WEBP).";
        if (existing + images.Count > MaxImagesPerProduct)
            return $"A product can have at most {MaxImagesPerProduct} photos ({existing} already).";
        foreach (var image in images)
        {
            var name = Path.GetFileName(image.FileName);
            var ext = Path.GetExtension(name).ToLowerInvariant();
            if (image.Length is 0 or > MaxImageBytes) return $"“{name}” must be between 1 byte and 5 MB.";
            if (!AllowedImageTypes.ContainsKey(ext)) return $"“{name}”: only JPG, PNG and WEBP are allowed.";
            if (!await ImageSignature.IsValidAsync(image.Content, ext, ct)) return $"“{name}” is not a valid image.";
            image.Content.Position = 0;
        }
        return null;
    }

    /// <summary>Stores the files, then saves every pending change with their rows; on failure the files are removed again.</summary>
    private async Task SaveWithImagesAsync(
        Guid productId, List<ProductImage> current, IReadOnlyList<ImageUpload> images, Guid actorId, CancellationToken ct)
    {
        var stored = new List<string>();
        try
        {
            var sortOrder = current.Count == 0 ? 0 : current.Max(i => i.SortOrder) + 1;
            foreach (var image in images)
            {
                var name = Path.GetFileName(image.FileName);
                var ext = Path.GetExtension(name).ToLowerInvariant();
                var fileName = await storage.SaveAsync(image.Content, ext, ct);
                stored.Add(fileName);
                products.AddImage(new ProductImage
                {
                    ProductId = productId,
                    FileName = fileName,
                    OriginalFileName = name,
                    ContentType = AllowedImageTypes[ext],
                    SizeBytes = image.Length,
                    SortOrder = sortOrder++,
                    IsPrimary = current.Count == 0 && stored.Count == 1,   // a product's first photo is its main one
                    CreatedBy = actorId
                });
            }
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var fileName in stored) await storage.DeleteAsync(fileName, CancellationToken.None);
            throw;
        }
    }

    private static string? Validate(ProductCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Name) || string.IsNullOrWhiteSpace(command.Sku))
            return "Name and SKU are required.";
        if (command.Price < 0 || command.StockQuantity < 0)
            return "Price and stock cannot be negative.";
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Slugify(string? name)
    {
        var slug = Regex.Replace((name ?? "").Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "product" : slug;
    }

    private async Task<string> UniqueSlugAsync(Guid tenantId, string baseSlug, CancellationToken ct)
    {
        var slug = baseSlug;
        var n = 0;
        while (await products.SlugExistsAsync(tenantId, slug, null, ct))
            slug = $"{baseSlug}-{++n}";
        return slug;
    }
}
