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

    public Task<List<ProductListItem>> ListAsync(Guid tenantId, CancellationToken ct) => queries.ListAsync(tenantId, ct);

    public Task<ProductDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) => queries.GetAsync(tenantId, id, ct);

    public async Task<Result<CreatedProduct>> CreateAsync(Guid tenantId, ProductCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result<CreatedProduct>.Invalid(error);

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
        await unitOfWork.SaveChangesAsync(ct);

        return Result<CreatedProduct>.Ok(new CreatedProduct(product.Id, product.Name, product.Slug, product.Sku));
    }

    public async Task<Result> UpdateAsync(Guid tenantId, Guid id, ProductCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result.Invalid(error);

        var product = await products.GetAsync(tenantId, id, ct);
        if (product is null) return Result.NotFound();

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

    public async Task<Result<string>> AddImageAsync(
        Guid tenantId, Guid id, Stream content, string originalFileName, long sizeBytes, Guid actorId, CancellationToken ct)
    {
        var product = await products.GetWithImagesAsync(tenantId, id, ct);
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
            IsPrimary = product.Images.Count == 0,
            CreatedBy = actorId
        });
        product.UpdatedBy = actorId;
        await unitOfWork.SaveChangesAsync(ct);
        return Result<string>.Ok(fileName);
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
