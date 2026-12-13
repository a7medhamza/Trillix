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
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedImageTypes = new()
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public Task<List<ProductListItem>> ListAsync(CancellationToken ct) => queries.ListAsync(ct);

    public Task<ProductDetails?> GetAsync(Guid id, CancellationToken ct) => queries.GetAsync(id, ct);

    public async Task<Result<CreatedProduct>> CreateAsync(CreateProductCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Name) || string.IsNullOrWhiteSpace(command.Sku) || command.Price < 0)
            return Result<CreatedProduct>.Invalid("Name and SKU are required; price cannot be negative.");

        var sku = command.Sku.Trim();
        if (await products.SkuExistsAsync(sku, null, ct))
            return Result<CreatedProduct>.Conflict("SKU already exists.");

        var product = new Product
        {
            Name = command.Name.Trim(),
            Slug = await UniqueSlugAsync(Slugify(command.Name), null, ct),
            Description = Clean(command.Description),
            Sku = sku,
            Price = command.Price,
            StockQuantity = command.StockQuantity,
            IsActive = true
        };
        products.Add(product);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<CreatedProduct>.Ok(new CreatedProduct(product.Id, product.Name, product.Slug, product.Sku));
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateProductCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Name) || string.IsNullOrWhiteSpace(command.Sku))
            return Result.Invalid("Name and SKU are required.");

        var product = await products.GetActiveAsync(id, ct);
        if (product is null) return Result.NotFound();

        var sku = command.Sku.Trim();
        if (await products.SkuExistsAsync(sku, id, ct))
            return Result.Conflict("SKU already exists.");

        var slug = string.IsNullOrWhiteSpace(command.Slug)
            ? await UniqueSlugAsync(Slugify(command.Name), id, ct)
            : command.Slug.Trim();
        if (await products.SlugExistsAsync(slug, id, ct))
            return Result.Conflict("Slug already exists.");

        product.Name = command.Name.Trim();
        product.Slug = slug;
        product.Description = Clean(command.Description);
        product.Sku = sku;
        product.IsActive = command.IsActive;
        if (command.IsDeleted) products.Remove(product);   // soft delete; a deleted product cannot be found to restore

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> UpdateInventoryAsync(Guid id, decimal price, int stockQuantity, CancellationToken ct)
    {
        if (price < 0 || stockQuantity < 0)
            return Result.Invalid("Price and stock cannot be negative.");

        var product = await products.GetActiveAsync(id, ct);
        if (product is null) return Result.NotFound();

        product.Price = price;
        product.StockQuantity = stockQuantity;
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var product = await products.GetActiveAsync(id, ct);
        if (product is null) return Result.NotFound();

        product.IsActive = false;
        products.Remove(product);   // soft delete
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<string>> AddImageAsync(
        Guid id, Stream content, string originalFileName, long sizeBytes, CancellationToken ct)
    {
        var product = await products.GetWithImagesAsync(id, ct);
        if (product is null) return Result<string>.NotFound();

        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (sizeBytes is 0 or > MaxImageBytes)
            return Result<string>.Invalid("File must be between 1 byte and 5 MB.");
        if (!AllowedImageTypes.TryGetValue(ext, out var contentType))
            return Result<string>.Invalid("Only JPG, PNG and WEBP are allowed.");
        if (!await ImageSignature.IsValidAsync(content, ext, ct))
            return Result<string>.Invalid("File is not a valid image.");
        content.Position = 0;

        var fileName = await storage.SaveAsync(content, ext, ct);
        products.AddImage(new ProductImage
        {
            ProductId = id,
            FileName = fileName,
            OriginalFileName = Path.GetFileName(originalFileName),
            ContentType = contentType,
            SizeBytes = sizeBytes,
            SortOrder = product.Images.Count,
            IsPrimary = product.Images.Count == 0
        });
        await unitOfWork.SaveChangesAsync(ct);
        return Result<string>.Ok(fileName);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Slugify(string name)
    {
        var slug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "product" : slug;
    }

    private async Task<string> UniqueSlugAsync(string baseSlug, Guid? excludeId, CancellationToken ct)
    {
        var slug = baseSlug;
        var n = 0;
        while (await products.SlugExistsAsync(slug, excludeId, ct))
            slug = $"{baseSlug}-{++n}";
        return slug;
    }
}
